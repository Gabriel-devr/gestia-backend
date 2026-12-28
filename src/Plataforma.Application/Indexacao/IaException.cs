namespace Plataforma.Application.Indexacao;

public enum MotivoDaIa
{
    /// <summary>Cota esgotada, serviço instável ou fora do ar. Atinge qualquer pedido.</summary>
    Indisponivel,

    /// <summary>Não respondeu no prazo. A causa pode ser só o que foi pedido.</summary>
    TempoEsgotado,

    /// <summary>Chave, plano ou modelo errado. Não se resolve sozinho.</summary>
    Configuracao,

    /// <summary>Recusou este pedido, ou respondeu fora do combinado.</summary>
    PedidoRecusado,
}

/// <summary>O serviço de IA não entregou o que foi pedido. Nunca leva a resposta dele nem o pedido.</summary>
public sealed class IaException(MotivoDaIa motivo) : Exception($"O serviço de IA falhou: {motivo}.")
{
    public MotivoDaIa Motivo { get; } = motivo;
}
