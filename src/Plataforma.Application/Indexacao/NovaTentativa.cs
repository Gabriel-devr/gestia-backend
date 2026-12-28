using Microsoft.Extensions.Logging;

namespace Plataforma.Application.Indexacao;

/// <summary>Repete uma vez o pedido que o serviço de IA recusou por uma causa que passa em segundos.</summary>
public sealed class NovaTentativa(TimeProvider tempo, ILogger<NovaTentativa> log)
{
    /// <summary>Além disso, a cota acabou, e quem espera na tela prefere saber logo.</summary>
    private static readonly TimeSpan MaiorEspera = TimeSpan.FromSeconds(3);

    /// <summary>Quando a recusa não diz quanto esperar.</summary>
    private static readonly TimeSpan EsperaComum = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Na sobrecarga, o serviço pede meio minuto, mas o pico costuma passar bem antes. Uma tentativa a
    /// mais não pesa.
    /// </summary>
    private static readonly TimeSpan EsperaNaSobrecarga = TimeSpan.FromSeconds(2);

    /// <exception cref="IaException">A segunda recusa, ou a primeira que não vale repetir.</exception>
    public async Task<T> ExecutarAsync<T>(
        Func<CancellationToken, Task<T>> pedir, CancellationToken cancelamento)
    {
        TimeSpan espera;
        try
        {
            return await pedir(cancelamento);
        }
        catch (IaException erro) when (EsperaDe(erro) is { } pedida && pedida <= MaiorEspera)
        {
            espera = pedida;
            log.LogWarning("{Erro} Nova tentativa em {Espera}.", erro.Message, espera);
        }

        await Task.Delay(espera, tempo, cancelamento);
        return await pedir(cancelamento);
    }

    /// <summary>Nulo se repetir não adianta.</summary>
    private static TimeSpan? EsperaDe(IaException erro) => erro.Motivo switch
    {
        MotivoDaIa.Indisponivel when erro.Sobrecarga => EsperaNaSobrecarga,
        MotivoDaIa.Indisponivel => erro.Espera ?? EsperaComum,
        MotivoDaIa.RespostaInvalida => TimeSpan.Zero,
        _ => null,
    };
}
