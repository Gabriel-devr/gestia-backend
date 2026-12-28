namespace Plataforma.Application.Indexacao;

public enum MotivoDaIa
{
    /// <summary>Cota esgotada, serviço instável ou fora do ar. Atinge qualquer pedido.</summary>
    Indisponivel,

    /// <summary>Não respondeu no prazo. A causa pode ser só o que foi pedido.</summary>
    TempoEsgotado,

    /// <summary>Chave, plano ou modelo errado. Não se resolve sozinho.</summary>
    Configuracao,

    /// <summary>Recusou este pedido.</summary>
    PedidoRecusado,

    /// <summary>Respondeu fora do combinado. Outra tentativa pode sair certa.</summary>
    RespostaInvalida,
}

/// <summary>O serviço de IA não entregou o que foi pedido. Nunca leva a resposta dele nem o pedido.</summary>
/// <param name="espera">Quanto o serviço pediu para esperar, se disse.</param>
/// <param name="sobrecarga">O serviço está cheio, e a cota não tem a ver com isso.</param>
public sealed class IaException(
    MotivoDaIa motivo, TimeSpan? espera = null, bool sobrecarga = false)
    : Exception($"O serviço de IA falhou: {motivo}.")
{
    public MotivoDaIa Motivo { get; } = motivo;

    public TimeSpan? Espera { get; } = espera;

    public bool Sobrecarga { get; } = sobrecarga;
}
