using System.Globalization;

namespace Plataforma.Application.Validacao;

/// <summary>
/// Lê ids, dias e enums que chegam como texto. O que não serve vira nulo, para a rota responder com a mensagem
/// do campo.
/// </summary>
public static class Leitura
{
    public static Guid? Id(string? texto) =>
        Guid.TryParseExact(texto, "D", out var id) ? id : null;

    /// <summary>Só no formato 2026-12-23, e só dia que existe.</summary>
    public static DateOnly? Dia(string? texto) => DateOnly.TryParseExact(
        texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia) ? dia : null;

    /// <summary>Só o nome exato vale: números e nomes combinados, que o .NET aceitaria, não.</summary>
    public static TEnum? Opcao<TEnum>(string? texto)
        where TEnum : struct, Enum =>
        Array.IndexOf(Enum.GetNames<TEnum>(), texto) >= 0 ? Enum.Parse<TEnum>(texto!) : null;
}
