using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Plataforma.Application.Assistente;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Equipes;
using Plataforma.Application.Indexacao;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Relatorios;

namespace Plataforma.Application.Relatorios;

/// <summary>
/// Gera o relatório de um período da equipe do endereço. Ele só é gravado no fim, pronto: falha ou
/// cancelamento não deixa nada.
/// </summary>
/// <remarks>
/// O texto não vai para o log. Nenhuma conexão com o banco fica aberta enquanto o serviço de IA responde.
/// </remarks>
public sealed partial class MontarRelatorio(
    IBanco banco,
    IUsuarioAtual atual,
    EquipeAtual equipeAtual,
    IRelogio relogio,
    LerPeriodo ler,
    RedigirRelatorio redigir,
    NovaTentativa tentativa,
    ConsultarRelatorios consultar,
    IOptions<OpcoesAssistente> opcoes,
    ILogger<MontarRelatorio> log)
{
    private static readonly ValidadorDePeriodo Validador = new();

    public async Task<Result<RelatorioDaEquipe>> ExecutarAsync(
        GerarRelatorio dados, CancellationToken cancelamento)
    {
        // Os números são os deste instante, e não os de quando o texto fica pronto.
        var (agora, hoje) = (relogio.Agora, relogio.Hoje);
        var periodo = new PeriodoPedido(
            Leitura.Dia(dados.PeriodoInicio), Leitura.Dia(dados.PeriodoFim), hoje);
        if (Validador.Conferir(periodo) is { } invalido)
        {
            return invalido;
        }

        var inicio = Stopwatch.GetTimestamp();
        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(cancelamento);
        prazo.CancelAfter(opcoes.Value.PrazoDoRelatorio);
        try
        {
            var lidos = await ler.ExecutarAsync(
                periodo.Inicio!.Value, periodo.Fim!.Value, hoje, prazo.Token);
            var redigido = await tentativa.ExecutarAsync(
                parar => redigir.ExecutarAsync(lidos, parar), prazo.Token);
            var relatorio = new Relatorio(
                equipeAtual.Equipe.Id,
                atual.Id!.Value,
                lidos.Inicio,
                lidos.Fim,
                Resumir(lidos.Totais),
                redigido.ConteudoMarkdown,
                redigido.TrechoIds,
                agora);
            await GravarAsync(relatorio, prazo.Token);
            Gerou(relatorio.Id, redigido.TrechoIds.Count, redigido.Recusadas, Milissegundos(inicio));
            return await consultar.ObterAsync(relatorio.Id, cancelamento);
        }
        catch (IaException erro)
        {
            log.Log(
                erro.Motivo == MotivoDaIa.Configuracao ? LogLevel.Critical : LogLevel.Warning,
                "Relatório não gerado em {Duracao} ms: {Motivo}.", Milissegundos(inicio), erro.Motivo);
            return erro.Motivo == MotivoDaIa.TempoEsgotado
                ? FalhasDoAssistente.Demorou
                : FalhasDoAssistente.Indisponivel;
        }
        catch (OperationCanceledException) when (!cancelamento.IsCancellationRequested)
        {
            log.LogWarning("Relatório não gerado em {Duracao} ms: prazo.", Milissegundos(inicio));
            return FalhasDoAssistente.Demorou;
        }
    }

    private async Task GravarAsync(Relatorio relatorio, CancellationToken cancelamento)
    {
        await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
        banco.Relatorios.Add(relatorio);
        await banco.SaveChangesAsync(cancelamento);
        cancelamento.ThrowIfCancellationRequested();
        // Sem cancelamento: interromper aqui deixaria a dúvida de se o relatório foi gravado.
        await transacao.CommitAsync(CancellationToken.None);
    }

    private static NumerosDoPeriodo Resumir(TotaisDoPeriodo totais) => new(
        totais.DecisoesPropostas,
        totais.DecisoesAprovadas,
        totais.DecisoesAguardando,
        totais.Acoes,
        totais.AcoesConcluidas,
        totais.AcoesAtrasadas,
        totais.DocumentosEnviados);

    private static long Milissegundos(long inicio) =>
        (long)Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Relatório {Relatorio} gerado com {Citacoes} citações em {Duracao} ms. Linhas recusadas por "
            + "um número que não é do período: {Recusadas}.")]
    private partial void Gerou(Guid relatorio, int citacoes, int recusadas, long duracao);
}
