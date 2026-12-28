using System.Text.Json;
using System.Text.Json.Serialization;

namespace Plataforma.Api.Configuracao;

/// <summary>
/// Recusa o caractere nulo, que o PostgreSQL não guarda. Sem isto, ele viraria um erro 500 em qualquer
/// rota que consulta ou grava texto.
/// </summary>
public sealed class TextoConverter : JsonConverter<string>
{
    public override string? Read(
        ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var texto = reader.GetString();
        return texto?.Contains('\0') == true
            ? throw new JsonException("O texto tem um caractere nulo.")
            : texto;
    }

    public override void Write(
        Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}
