using System.Text.RegularExpressions;

namespace Plataforma.Domain.Organizacoes;

/// <summary>
/// CNPJ guardado sem pontuação e exibido com ela. As doze primeiras posições aceitam letras desde
/// 2026. O dígito verificador não é conferido.
/// </summary>
public static partial class Cnpj
{
    public const int Tamanho = 14;

    public static string Normalizar(string? cnpj) =>
        Pontuacao().Replace(cnpj ?? "", "").ToUpperInvariant();

    public static bool Valido(string normalizado) => Formato().IsMatch(normalizado);

    /// <summary><c>12345678000190</c> vira <c>12.345.678/0001-90</c>.</summary>
    public static string Formatar(string normalizado) =>
        $"{normalizado[..2]}.{normalizado[2..5]}.{normalizado[5..8]}/{normalizado[8..12]}-{normalizado[12..]}";

    [GeneratedRegex(@"[.\-/\s]")]
    private static partial Regex Pontuacao();

    [GeneratedRegex(@"^[A-Z0-9]{12}[0-9]{2}\z")]
    private static partial Regex Formato();
}
