using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Documentos;
using Plataforma.Domain.Documentos;

namespace Plataforma.Application.Indexacao;

/// <summary>
/// Lê o arquivo de um documento reservado e grava o que a busca e as citações usam. Nada aparece antes do
/// fim: ou entra tudo, ou nada.
/// </summary>
public sealed class IndexarDocumento(
    IBanco banco,
    IFilaDeIndexacao fila,
    IArmazenamento armazenamento,
    IExtratorDeTexto extrator,
    IGeradorEmbedding embeddings,
    SugerirPerguntas sugerir,
    NovaTentativa tentativa,
    RitmoDaIndexacao ritmo,
    IRelogio relogio,
    IOptions<OpcoesIndexacao> opcoes,
    ILogger<IndexarDocumento> log)
{
    /// <summary>Folga larga até os 10 minutos da reserva, sem um comando no banco a cada pedido.</summary>
    private static readonly TimeSpan IntervaloDaRenovacao = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Um texto só de frases curtas renderia mais linhas do que o limite de parágrafos faz supor.
    /// </summary>
    private const int TrechosPorParagrafo = 3;

    private const int LinhasPorGravacao = 500;

    /// <returns>Falso se outro pegou o documento: o trabalho foi descartado.</returns>
    /// <exception cref="ArquivoRecusadoException"/>
    /// <exception cref="ArmazenamentoException"/>
    /// <exception cref="IaException"/>
    public async Task<bool> ExecutarAsync(Reserva reserva, CancellationToken cancelamento)
    {
        var documento = await banco.Documentos.AsNoTracking()
            .SingleAsync(d => d.Id == reserva.DocumentoId, cancelamento);
        var texto = await LerAsync(documento, cancelamento);
        var trechos = MontadorDeTrechos.Montar(documento, texto.Paragrafos, relogio.Agora);
        if (trechos.Count > (long)opcoes.Value.Paragrafos * TrechosPorParagrafo)
        {
            throw ArquivoRecusadoException.GrandeDemais();
        }

        var montados = MontadorDeBlocos.Montar(trechos);
        // A leitura já levou um tempo que não se sabe.
        var renovadaEm = DateTimeOffset.MinValue;
        var blocos = new List<BlocoBusca>(montados.Count);
        foreach (var bloco in montados)
        {
            if (!await SegurarReservaAsync())
            {
                return false;
            }

            await ritmo.EsperarAVezAsync(cancelamento);
            var vetor = await embeddings.DoDocumentoAsync(
                documento.Titulo, bloco.Conteudo, cancelamento);
            blocos.Add(new BlocoBusca(
                documento, bloco.OrdemInicial, bloco.OrdemFinal, bloco.Conteudo, vetor, bloco.Tokens,
                relogio.Agora));
        }

        if (!await SegurarReservaAsync())
        {
            return false;
        }

        var perguntas = await SugerirAsync(documento, montados, cancelamento);
        return await ConcluirAsync(
            reserva, texto.TotalPaginas, trechos, blocos, perguntas, cancelamento);

        async Task<bool> SegurarReservaAsync()
        {
            if (relogio.Agora - renovadaEm < IntervaloDaRenovacao)
            {
                return true;
            }

            renovadaEm = relogio.Agora;
            return await fila.RenovarAsync(reserva, cancelamento);
        }
    }

    private async Task<TextoExtraido> LerAsync(Documento documento, CancellationToken cancelamento)
    {
        var formato = FormatoDeArquivo.De(documento.MimeType) ?? throw ArquivoRecusadoException.Ilegivel();
        var arquivo = CriarTemporario();
        Download download;
        try
        {
            download = await armazenamento.BaixarAsync(
                documento.CaminhoStorage, arquivo, Documento.TamanhoMaximoBytes, cancelamento);
        }
        catch
        {
            await arquivo.DisposeAsync();
            throw;
        }

        if (download != Download.Completo)
        {
            await arquivo.DisposeAsync();
            throw download == Download.NaoExiste
                ? ArquivoRecusadoException.Ausente()
                : ArquivoRecusadoException.GrandeDemais();
        }

        arquivo.Position = 0;
        var texto = await extrator.ExtrairAsync(formato, arquivo, cancelamento);
        return texto.Paragrafos.Count > 0 ? texto : throw ArquivoRecusadoException.SemTexto(formato);
    }

    /// <summary>
    /// Em disco, porque a memória do serviço é pouca e os leitores precisam ir e voltar no arquivo. O
    /// sistema o apaga quando é fechado, e só esta conta o lê.
    /// </summary>
    private static FileStream CriarTemporario()
    {
        var opcoes = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.ReadWrite,
            Share = FileShare.None,
            Options = FileOptions.DeleteOnClose,
            BufferSize = 64 * 1024,
        };
        if (!OperatingSystem.IsWindows())
        {
            opcoes.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        return new FileStream(
            Path.Combine(Path.GetTempPath(), $"gestia-{Guid.NewGuid():N}.tmp"), opcoes);
    }

    /// <summary>As sugestões são um extra: sem elas, o documento continua servindo às respostas.</summary>
    private async Task<IReadOnlyList<string>> SugerirAsync(
        Documento documento, List<BlocoMontado> blocos, CancellationToken cancelamento)
    {
        try
        {
            return await tentativa.ExecutarAsync(
                async parar =>
                {
                    await ritmo.EsperarAVezAsync(parar);
                    return await sugerir.ExecutarAsync(documento.Titulo, blocos, parar);
                },
                cancelamento);
        }
        catch (IaException erro)
        {
            log.Log(
                erro.Motivo == MotivoDaIa.Configuracao ? LogLevel.Critical : LogLevel.Warning,
                "Documento {Documento} ficou sem perguntas sugeridas: {Motivo}.",
                documento.Id, erro.Motivo);
            return [];
        }
    }

    private async Task<bool> ConcluirAsync(
        Reserva reserva,
        int totalPaginas,
        List<TrechoDocumento> trechos,
        List<BlocoBusca> blocos,
        IReadOnlyList<string> perguntas,
        CancellationToken cancelamento)
    {
        await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
        // Primeiro, porque trava a linha: quem mais disputar o documento espera e vê que perdeu.
        if (!await fila.ConcluirAsync(reserva, totalPaginas, cancelamento))
        {
            return false;
        }

        var id = reserva.DocumentoId;
        await banco.PerguntasSugeridas.Where(p => p.DocumentoId == id).ExecuteDeleteAsync(cancelamento);
        await banco.BlocosBusca.Where(b => b.DocumentoId == id).ExecuteDeleteAsync(cancelamento);
        await banco.TrechosDocumento.Where(t => t.DocumentoId == id).ExecuteDeleteAsync(cancelamento);

        var documento = await banco.Documentos.AsNoTracking().SingleAsync(d => d.Id == id, cancelamento);
        await GravarAsync(banco.TrechosDocumento, trechos, cancelamento);
        await GravarAsync(banco.BlocosBusca, blocos, cancelamento);
        await GravarAsync(
            banco.PerguntasSugeridas,
            [.. perguntas.Select(p => new PerguntaSugerida(documento, p, relogio.Agora))],
            cancelamento);

        // Sem cancelamento: interromper aqui deixaria a dúvida de se o documento foi indexado.
        await transacao.CommitAsync(CancellationToken.None);
        return true;
    }

    /// <summary>Em partes, para o EF não acompanhar milhares de linhas ao mesmo tempo.</summary>
    private async Task GravarAsync<T>(DbSet<T> tabela, List<T> linhas, CancellationToken cancelamento)
        where T : class
    {
        foreach (var parte in linhas.Chunk(LinhasPorGravacao))
        {
            tabela.AddRange(parte);
            await banco.SaveChangesAsync(cancelamento);
            foreach (var linha in parte)
            {
                tabela.Entry(linha).State = EntityState.Detached;
            }
        }
    }
}
