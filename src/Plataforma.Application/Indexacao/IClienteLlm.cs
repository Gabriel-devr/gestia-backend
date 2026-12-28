using System.Text.Json.Nodes;

namespace Plataforma.Application.Indexacao;

/// <param name="Instrucao">O que fazer. É a única parte que o modelo deve obedecer.</param>
/// <param name="Entrada">O material do pedido. Texto de documento entra aqui, delimitado.</param>
/// <param name="Esquema">JSON Schema da resposta.</param>
public sealed record PedidoAoLlm(string Instrucao, string Entrada, JsonObject Esquema);

/// <summary>Modelo de linguagem, sem nenhuma ferramenta.</summary>
/// <remarks>Falha do serviço chega como <see cref="IaException"/>.</remarks>
public interface IClienteLlm
{
    /// <summary>O texto da resposta. O formato foi pedido, mas quem chama precisa conferir.</summary>
    Task<string> GerarJsonAsync(PedidoAoLlm pedido, CancellationToken cancelamento);
}
