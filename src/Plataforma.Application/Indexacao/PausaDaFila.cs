namespace Plataforma.Application.Indexacao;

/// <summary>
/// Espera da fila inteira, quando a recusa do serviço de IA atingiria qualquer documento. Fica só na
/// memória: depois de um reinício, custa um pedido a mais.
/// </summary>
public sealed class PausaDaFila
{
    public static readonly TimeSpan PorConfiguracao = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan Menor = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Maior = TimeSpan.FromHours(1);

    private DateTimeOffset _ate = DateTimeOffset.MinValue;
    private TimeSpan _proxima = Menor;

    public bool Vale(DateTimeOffset agora) => agora < _ate;

    /// <summary>Cota ou instabilidade: a espera dobra a cada recusa seguida, de 1 minuto a 1 hora.</summary>
    public TimeSpan CrescerDesde(DateTimeOffset agora)
    {
        var espera = _proxima;
        _ate = agora + espera;
        _proxima = espera * 2 < Maior ? espera * 2 : Maior;
        return espera;
    }

    public TimeSpan PararPorConfiguracao(DateTimeOffset agora)
    {
        _ate = agora + PorConfiguracao;
        return PorConfiguracao;
    }

    /// <summary>Um documento foi indexado: o serviço voltou.</summary>
    public void Zerar()
    {
        _ate = DateTimeOffset.MinValue;
        _proxima = Menor;
    }
}
