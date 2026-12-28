using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Plataforma.Application.Acesso;
using Plataforma.Application.Comum;
using Plataforma.Application.Indexacao;
using Plataforma.Infrastructure.Ia;

namespace Plataforma.Infrastructure.Indexacao;

/// <summary>Consulta a fila de tempos em tempos e indexa um documento por vez.</summary>
/// <remarks>Nenhuma falha daqui pode derrubar a API: entrar e decidir não dependem da indexação.</remarks>
public sealed partial class IndexadorWorker(
    CicloDeIndexacao ciclo,
    IServiceScopeFactory escopos,
    IRelogio relogio,
    ILogger<IndexadorWorker> log) : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan IntervaloDaLimpeza = TimeSpan.FromDays(1);

    private DateTimeOffset _proximaLimpeza = DateTimeOffset.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await TentarAsync(ConferirModelosAsync, stoppingToken);
            while (true)
            {
                await TentarAsync(LimparSessoesAsync, stoppingToken);
                if (!await TentarAsync(ciclo.ExecutarAsync, stoppingToken))
                {
                    await Task.Delay(Intervalo, stoppingToken);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // A API está parando.
        }
        catch (Exception erro) when (stoppingToken.IsCancellationRequested)
        {
            Falhou(erro);
        }
    }

    /// <summary>Avisa de chave ou modelo errado antes de alguém enviar um arquivo.</summary>
    private async Task<bool> ConferirModelosAsync(CancellationToken cancelamento)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var falhas = await escopo.ServiceProvider.GetRequiredService<IModelosDeIa>()
            .ConferirAsync(cancelamento);
        foreach (var falha in falhas)
        {
            ModeloFalhou(
                falha.Modelo,
                falha.Motivo,
                falha.ParaIndexar
                    ? "nenhum documento novo é indexado e o assistente não responde"
                    : "o assistente não responde e os documentos são indexados sem perguntas sugeridas");
        }

        return true;
    }

    private async Task<bool> LimparSessoesAsync(CancellationToken cancelamento)
    {
        if (relogio.Agora < _proximaLimpeza)
        {
            return false;
        }

        // Antes de limpar: se falhar, tentar de novo a cada consulta só encheria o log.
        _proximaLimpeza = relogio.Agora + IntervaloDaLimpeza;
        await using var escopo = escopos.CreateAsyncScope();
        var apagados = await escopo.ServiceProvider.GetRequiredService<LimparSessoes>()
            .ExecutarAsync(cancelamento);
        Limpou(apagados);
        return true;
    }

    /// <summary>Falha vira log. Falso também quando falhou, para a próxima tentativa esperar.</summary>
    private async Task<bool> TentarAsync(
        Func<CancellationToken, Task<bool>> acao, CancellationToken cancelamento)
    {
        try
        {
            return await acao(cancelamento);
        }
        catch (Exception erro) when (!cancelamento.IsCancellationRequested)
        {
            Falhou(erro);
            return false;
        }
    }

    [LoggerMessage(
        Level = LogLevel.Critical,
        Message = "O modelo {Modelo} do Gemini não respondeu bem: {Motivo}. Enquanto isso durar, "
            + "{Consequencia}. Confira as variáveis Gemini__.")]
    private partial void ModeloFalhou(string modelo, MotivoDaIa motivo, string consequencia);

    [LoggerMessage(
        Level = LogLevel.Information, Message = "Tokens de renovação vencidos apagados: {Quantos}.")]
    private partial void Limpou(int quantos);

    [LoggerMessage(Level = LogLevel.Error, Message = "O worker de indexação falhou e vai tentar de novo.")]
    private partial void Falhou(Exception erro);
}
