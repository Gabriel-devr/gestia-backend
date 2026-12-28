namespace Plataforma.Application.Validacao;

/// <summary>
/// Lê ids e enums que chegam como texto. O que não serve vira nulo, para a rota responder com a mensagem
/// do campo.
/// </summary>
public static class Leitura
{
    public static Guid? Id(string? texto) =>
        Guid.TryParseExact(texto, "D", out var id) ? id : null;

    /// <summary>Só o nome exato vale: números e nomes combinados, que o .NET aceitaria, não.</summary>
    public static TEnum? Opcao<TEnum>(string? texto)
        where TEnum : struct, Enum =>
        Array.IndexOf(Enum.GetNames<TEnum>(), texto) >= 0 ? Enum.Parse<TEnum>(texto!) : null;
}
