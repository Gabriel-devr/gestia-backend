using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Plataforma.Api.Configuracao;

/// <summary>Instante em UTC com três casas e <c>Z</c>, igual ao <c>toISOString()</c> do JavaScript.</summary>
public sealed class InstanteUtcConverter : JsonConverter<DateTimeOffset>
{
    public override DateTimeOffset Read(
        ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetDateTimeOffset();

    public override void Write(
        Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.UtcDateTime.ToString(
            "yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
}
