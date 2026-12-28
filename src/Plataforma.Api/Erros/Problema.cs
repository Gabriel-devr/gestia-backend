using System.Text.Json.Serialization;

namespace Plataforma.Api.Erros;

/// <summary>
/// Corpo de erro da API. É um tipo próprio porque o do ASP.NET Core acrescenta <c>type</c> e
/// <c>traceId</c> a toda resposta, e o contrato não os tem.
/// </summary>
public sealed record Problema(int Status, string Title)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Detail { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, string[]>? Errors { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Codigo { get; init; }

    /// <summary>Só nos erros 500, para achar a falha no log.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TraceId { get; init; }
}
