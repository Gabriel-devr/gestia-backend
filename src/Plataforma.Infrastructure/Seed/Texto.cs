using System.Globalization;
using System.Text;

namespace Plataforma.Infrastructure.Seed;

internal static class Texto
{
    /// <summary>Em minúsculas e sem acentos.</summary>
    public static string SemAcentos(string texto) => string.Concat(
        texto.Normalize(NormalizationForm.FormD).Where(
            c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
        .ToLowerInvariant();
}
