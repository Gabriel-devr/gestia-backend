namespace Plataforma.Api.Configuracao;

public sealed class OpcoesProxy
{
    /// <summary>Valor que o proxy do site envia para provar que o pedido passou por ele.</summary>
    public string Segredo { get; set; } = "";
}
