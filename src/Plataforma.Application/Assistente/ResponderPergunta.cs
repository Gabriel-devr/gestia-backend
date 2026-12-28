using System.Diagnostics;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Equipes;
using Plataforma.Application.Indexacao;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Consultas;
using Plataforma.Domain.Documentos;

namespace Plataforma.Application.Assistente;

/// <summary>
/// Responde a uma pergunta com os documentos vigentes da equipe. A consulta só é gravada no fim, pronta:
/// falha ou cancelamento não deixa nada.
/// </summary>
/// <remarks>
/// O texto da pergunta, dos documentos e da resposta não vai para o log. Nenhuma conexão com o banco fica
/// aberta enquanto o serviço de IA responde.
/// </remarks>
public sealed partial class ResponderPergunta(
    IBanco banco,
    IUsuarioAtual atual,
    EquipeAtual equipeAtual,
    IRelogio relogio,
    IGeradorEmbedding embeddings,
    IBuscaDeBlocos busca,
    RedigirResposta redigir,
    NovaTentativa tentativa,
    ConsultarHistorico historico,
    IValidator<Perguntar> validador,
    IOptions<OpcoesAssistente> opcoes,
    ILogger<ResponderPergunta> log)
{
    private const int BlocosPorPergunta = 6;

    /// <summary>
    /// A hora em que um documento passa a valer é definida pouco antes de ele aparecer no banco. Uma
    /// pergunta nesse intervalo ainda não o viu.
    /// </summary>
    private const int MinutosDeFolga = 1;

    public async Task<Result<ConsultaDaEquipe>> ExecutarAsync(
        Perguntar dados, CancellationToken cancelamento)
    {
        // Um documento que mudar daqui em diante não foi levado em conta.
        var chegouEm = relogio.Agora;
        if (validador.Conferir(dados) is { } invalido)
        {
            return invalido;
        }

        var inicio = Stopwatch.GetTimestamp();
        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(cancelamento);
        prazo.CancelAfter(opcoes.Value.Prazo);
        try
        {
            var pergunta = dados.Pergunta!.Trim();
            var consulta = await ReaproveitarAsync(pergunta, chegouEm, prazo.Token)
                ?? await ResponderAsync(pergunta, chegouEm, prazo.Token);
            Respondeu(consulta.Id, consulta.Citacoes.Count, Milissegundos(inicio));
            return await historico.ObterAsync(consulta.Id, cancelamento);
        }
        catch (IaException erro)
        {
            log.Log(
                erro.Motivo == MotivoDaIa.Configuracao ? LogLevel.Critical : LogLevel.Warning,
                "Pergunta sem resposta em {Duracao} ms: {Motivo}.",
                Milissegundos(inicio), erro.Motivo);
            return erro.Motivo == MotivoDaIa.TempoEsgotado
                ? FalhasDoAssistente.Demorou
                : FalhasDoAssistente.Indisponivel;
        }
        catch (OperationCanceledException) when (!cancelamento.IsCancellationRequested)
        {
            log.LogWarning("Pergunta sem resposta em {Duracao} ms: prazo.", Milissegundos(inicio));
            return FalhasDoAssistente.Demorou;
        }
    }

    /// <summary>
    /// Copia a resposta que a mesma pergunta já teve na equipe, se todas as fontes ainda valem e nenhum
    /// documento entrou na busca depois dela.
    /// </summary>
    private async Task<Consulta?> ReaproveitarAsync(
        string pergunta, DateTimeOffset chegouEm, CancellationToken cancelamento)
    {
        if (!opcoes.Value.ReaproveitarRespostas)
        {
            return null;
        }

        var equipeId = equipeAtual.Equipe.Id;
        var anterior = await banco.Consultas
            .Where(c => c.EquipeId == equipeId && c.Pergunta == pergunta && c.EncontrouEvidencia
                && c.Citacoes.All(x => x.Trecho.Documento.Status == StatusDocumento.Vigente)
                && !banco.Documentos.Any(d => d.EquipeId == equipeId
                    && d.Status == StatusDocumento.Vigente
                    && d.StatusIndexacao == StatusIndexacao.Indexado
                    && d.IndexadoEm > c.CriadoEm.AddMinutes(-MinutosDeFolga)))
            .OrderByDescending(c => c.CriadoEm).ThenBy(c => c.Id)
            .Select(c => new
            {
                c.Id,
                c.Resposta,
                Citacoes = c.Citacoes.OrderBy(x => x.Ordem)
                    .Select(x => new { x.TrechoId, x.Trecho.DocumentoId }).ToList(),
            })
            .FirstOrDefaultAsync(cancelamento);
        if (anterior is null)
        {
            return null;
        }

        var consulta = Nova(
            pergunta, new(anterior.Resposta, [.. anterior.Citacoes.Select(c => c.TrechoId)]), chegouEm);
        if (!await GravarAsync(
            consulta, [.. anterior.Citacoes.Select(c => c.DocumentoId).Distinct()], cancelamento))
        {
            return null;
        }

        Reaproveitou(consulta.Id, anterior.Id);
        return consulta;
    }

    private async Task<Consulta> ResponderAsync(
        string pergunta, DateTimeOffset chegouEm, CancellationToken cancelamento)
    {
        var limpa = TextoLimpo.De(pergunta);
        var vetor = await tentativa.ExecutarAsync(
            parar => embeddings.DaPerguntaAsync(limpa, parar), cancelamento);

        // Só se repete se um documento sair de vigência no meio, e o prazo da pergunta é o limite.
        while (true)
        {
            var paragrafos = await ProcurarAsync(vetor, cancelamento);
            var resposta = paragrafos.Count == 0
                ? RespostaRedigida.NaoEncontrei
                : await tentativa.ExecutarAsync(
                    parar => redigir.ExecutarAsync(pergunta, paragrafos, parar), cancelamento);
            var consulta = Nova(pergunta, resposta, chegouEm);

            // Confere todos os enviados: a resposta pode ter usado um deles sem citar.
            Guid[] lidos = resposta.TrechoIds.Count == 0
                ? []
                : [.. paragrafos.Select(p => p.DocumentoId).Distinct()];
            if (await GravarAsync(consulta, lidos, cancelamento))
            {
                return consulta;
            }

            log.LogInformation(
                "Um documento saiu de vigência enquanto a pergunta era respondida. Procurando de novo.");
        }
    }

    /// <summary>Os parágrafos dos blocos mais próximos, com os do documento mais próximo na frente.</summary>
    private async Task<List<ParagrafoEnviado>> ProcurarAsync(
        float[] vetor, CancellationToken cancelamento)
    {
        var inicio = Stopwatch.GetTimestamp();
        var blocos = await busca.ProcurarAsync(
            equipeAtual.Equipe.Id, vetor, BlocosPorPergunta, cancelamento);
        var ids = blocos.Where(b => b.Distancia <= opcoes.Value.LimiteDeDistancia)
            .Select(b => b.Id).ToArray();
        Procurou(
            blocos.Count, ids.Length, blocos.Count > 0 ? blocos[0].Distancia : null,
            blocos.Count > 0 ? blocos[^1].Distancia : null, opcoes.Value.LimiteDeDistancia,
            Milissegundos(inicio));
        if (ids.Length == 0)
        {
            return [];
        }

        var linhas = await banco.BlocosBusca
            .Where(b => ids.Contains(b.Id))
            .SelectMany(
                b => banco.TrechosDocumento.Where(t => t.DocumentoId == b.DocumentoId
                    && t.Ordem >= b.OrdemInicial && t.Ordem <= b.OrdemFinal),
                (b, t) => new
                {
                    BlocoId = b.Id,
                    t.Ordem,
                    Paragrafo = new ParagrafoEnviado(
                        t.Id, t.DocumentoId, t.Documento.Titulo, t.Secao, t.EhTitulo, t.Conteudo),
                })
            .ToListAsync(cancelamento);

        // Blocos vizinhos repetem um trecho, que vai uma vez só.
        return
        [
            .. linhas
                .GroupBy(l => l.Paragrafo.DocumentoId)
                .OrderBy(d => d.Min(l => Array.IndexOf(ids, l.BlocoId)))
                .SelectMany(d => d.DistinctBy(l => l.Paragrafo.TrechoId).OrderBy(l => l.Ordem))
                .Select(l => l.Paragrafo),
        ];
    }

    private Consulta Nova(string pergunta, RespostaRedigida resposta, DateTimeOffset chegouEm) => new(
        equipeAtual.Equipe.Id, atual.Id!.Value, pergunta, resposta.Texto, resposta.TrechoIds, chegouEm);

    /// <param name="documentoIds">Os que sustentam a resposta e precisam valer até ela ser gravada.</param>
    /// <returns>Falso, sem gravar, se um deles saiu de vigência.</returns>
    private async Task<bool> GravarAsync(
        Consulta consulta, IReadOnlyCollection<Guid> documentoIds, CancellationToken cancelamento)
    {
        await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
        if (documentoIds.Count > 0
            && await banco.TravarVigentesAsync(consulta.EquipeId, documentoIds, cancelamento)
                != documentoIds.Count)
        {
            return false;
        }

        banco.Consultas.Add(consulta);
        await banco.SaveChangesAsync(cancelamento);
        cancelamento.ThrowIfCancellationRequested();
        // Sem cancelamento: interromper aqui deixaria a dúvida de se a consulta foi gravada.
        await transacao.CommitAsync(CancellationToken.None);
        return true;
    }

    private static long Milissegundos(long inicio) =>
        (long)Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Busca do assistente: {Blocos} blocos, {Usados} dentro do limite, distância de {Menor:0.000} "
            + "a {Maior:0.000}, limite {Limite}, em {Duracao} ms.")]
    private partial void Procurou(
        int blocos, int usados, double? menor, double? maior, double limite, long duracao);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Consulta {Consulta} respondida com {Citacoes} citações em {Duracao} ms.")]
    private partial void Respondeu(Guid consulta, int citacoes, long duracao);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Consulta {Consulta} reaproveitou a resposta da consulta {Anterior}.")]
    private partial void Reaproveitou(Guid consulta, Guid anterior);
}
