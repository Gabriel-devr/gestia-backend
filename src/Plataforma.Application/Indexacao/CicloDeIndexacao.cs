using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Plataforma.Application.Comum;

namespace Plataforma.Application.Indexacao;

/// <summary>Pega um documento da fila, indexa e registra o que aconteceu com ele.</summary>
public sealed class CicloDeIndexacao(
    IServiceScopeFactory escopos, PausaDaFila pausa, IRelogio relogio, ILogger<CicloDeIndexacao> log)
{
    public const string NaoTerminou = "A indexação não terminou. Envie o arquivo de novo.";
    private const string SemResposta =
        "O serviço de IA não respondeu a tempo. Envie o arquivo de novo.";
    private const string ForaDoAr =
        "A indexação está fora do ar por um problema nosso. Envie o arquivo de novo mais tarde.";

    private static readonly TimeSpan PrazoDaIa = TimeSpan.FromDays(3);

    /// <summary>Menor, porque uma chave errada não se conserta sozinha, e quem enviou precisa saber.</summary>
    private static readonly TimeSpan PrazoDaConfiguracao = TimeSpan.FromHours(1);

    private static readonly TimeSpan EsperaPorDemora = TimeSpan.FromMinutes(15);

    /// <summary>Uma por tentativa gasta. Depois da última, o documento não volta à fila.</summary>
    private static readonly TimeSpan[] EsperasPorFalha =
    [
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15),
        TimeSpan.FromMinutes(30),
    ];

    /// <summary>De quanto a API dispõe para devolver o documento quando está sendo desligada.</summary>
    private static readonly TimeSpan PrazoDoRegistro = TimeSpan.FromSeconds(10);

    public const int MaximoDeTentativas = 5;

    /// <returns>Falso se não havia o que fazer agora.</returns>
    public async Task<bool> ExecutarAsync(CancellationToken cancelamento)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var fila = escopo.ServiceProvider.GetRequiredService<IFilaDeIndexacao>();
        if (await fila.EncerrarEsgotadosAsync(cancelamento) is > 0 and var encerrados)
        {
            log.LogError("Documentos encerrados por esgotar as tentativas: {Quantos}.", encerrados);
        }

        if (pausa.Vale(relogio.Agora) || cancelamento.IsCancellationRequested)
        {
            return false;
        }

        // Sem cancelamento: interromper aqui poderia reservar um documento sem que ninguém soubesse.
        if (await fila.PegarAsync(CancellationToken.None) is not { } reserva)
        {
            return false;
        }

        escopo.ServiceProvider.GetRequiredService<IContextoOrganizacao>().Definir(reserva.OrganizacaoId);
        log.LogInformation(
            "Indexação do documento {Documento} começou, tentativa {Tentativa}.",
            reserva.DocumentoId, reserva.Tentativa);
        try
        {
            cancelamento.ThrowIfCancellationRequested();
            if (await escopo.ServiceProvider.GetRequiredService<IndexarDocumento>()
                .ExecutarAsync(reserva, cancelamento))
            {
                pausa.Zerar();
                log.LogInformation("Documento {Documento} indexado.", reserva.DocumentoId);
            }
            else
            {
                AvisarPerda(reserva);
            }
        }
        catch (Exception erro)
        {
            await RegistrarFalhaAsync(reserva, erro, parando: cancelamento.IsCancellationRequested);
        }

        return true;
    }

    private async Task RegistrarFalhaAsync(Reserva reserva, Exception erro, bool parando)
    {
        // Outro escopo: o da indexação pode ter ficado com uma transação ou gravação pela metade.
        await using var escopo = escopos.CreateAsyncScope();
        escopo.ServiceProvider.GetRequiredService<IContextoOrganizacao>().Definir(reserva.OrganizacaoId);
        var fila = escopo.ServiceProvider.GetRequiredService<IFilaDeIndexacao>();
        using var prazo = new CancellationTokenSource(PrazoDoRegistro);

        var valeu = (erro, parando) switch
        {
            (ArquivoRecusadoException recusa, _) => await RecusarAsync(recusa.Message),
            (IaException { Motivo: MotivoDaIa.Indisponivel }, _) =>
                await DevolverPelaIaAsync(
                    pausa.CrescerDesde(relogio.Agora), PrazoDaIa, SemResposta),
            (IaException { Motivo: MotivoDaIa.TempoEsgotado }, _) =>
                await DevolverPelaIaAsync(EsperaPorDemora, PrazoDaIa, SemResposta),
            (IaException { Motivo: MotivoDaIa.Configuracao }, _) =>
                await PararPorConfiguracaoAsync(),
            (_, true) => await DevolverAoPararAsync(),
            _ => await GastarTentativaAsync(),
        };
        if (!valeu)
        {
            AvisarPerda(reserva);
        }

        Task<bool> RecusarAsync(string motivo)
        {
            log.LogWarning(
                "Documento {Documento} não foi indexado: {Motivo}", reserva.DocumentoId, motivo);
            return fila.RecusarAsync(reserva, motivo, prazo.Token);
        }

        Task<bool> DevolverPelaIaAsync(TimeSpan espera, TimeSpan limite, string motivo)
        {
            // A recusa não gasta tentativa. Sem um limite, o documento voltaria à fila para sempre.
            if (relogio.Agora - reserva.EnviadoEm > limite)
            {
                return RecusarAsync(motivo);
            }

            log.LogWarning(
                "Documento {Documento} volta à fila em {Espera}: {Motivo}",
                reserva.DocumentoId, espera, erro.Message);
            return fila.DevolverAsync(reserva, espera, contarTentativa: false, prazo.Token);
        }

        Task<bool> PararPorConfiguracaoAsync()
        {
            log.LogCritical(
                "O serviço de IA recusou a chave, o plano ou o modelo. Confira as variáveis Gemini__. A "
                    + "fila de indexação tenta de novo em {Espera}.",
                PausaDaFila.PorConfiguracao);
            return DevolverPelaIaAsync(
                pausa.PararPorConfiguracao(relogio.Agora), PrazoDaConfiguracao, ForaDoAr);
        }

        Task<bool> DevolverAoPararAsync()
        {
            log.LogInformation(
                "Documento {Documento} volta à fila porque a API está parando.", reserva.DocumentoId);
            return fila.DevolverAsync(reserva, TimeSpan.Zero, contarTentativa: false, prazo.Token);
        }

        Task<bool> GastarTentativaAsync()
        {
            // Sem a mensagem, que pode trazer texto do documento. O lugar da falha já ajuda.
            log.LogError(
                "Falha ao indexar o documento {Documento}, tentativa {Tentativa}: {Tipo}\n{Pilha}",
                reserva.DocumentoId, reserva.Tentativa, erro.GetType().Name, erro.StackTrace);
            return reserva.Tentativa >= MaximoDeTentativas
                ? RecusarAsync(NaoTerminou)
                : fila.DevolverAsync(
                    reserva, EsperasPorFalha[reserva.Tentativa - 1], contarTentativa: true, prazo.Token);
        }
    }

    private void AvisarPerda(Reserva reserva) => log.LogWarning(
        "Documento {Documento} já era de outra reserva. O trabalho foi descartado.",
        reserva.DocumentoId);
}
