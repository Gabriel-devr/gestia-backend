namespace Plataforma.Application.Acesso;

public sealed class OpcoesSessao
{
    /// <summary>Validade de cada token de renovação. Renovar recomeça a contagem.</summary>
    public int DiasRenovacao { get; set; } = 7;
}
