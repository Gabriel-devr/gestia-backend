using System.Globalization;
using System.Text;

namespace Plataforma.Application.Indexacao;

public static class TextoLimpo
{
    /// <summary>
    /// Uma linha só, sem o que o PostgreSQL ou o JSON recusam (caractere nulo e meio par substituto) e com
    /// os acentos em um caractere só, para a busca e a comparação não verem palavras diferentes.
    /// </summary>
    public static string De(string texto)
    {
        var limpo = new StringBuilder(texto.Length);
        var espaco = false;
        for (var i = 0; i < texto.Length; i++)
        {
            var c = texto[i];
            if (char.IsWhiteSpace(c))
            {
                espaco = true;
                continue;
            }

            var par = char.IsHighSurrogate(c) && i + 1 < texto.Length
                && char.IsLowSurrogate(texto[i + 1]);
            if (!par && !Serve(c))
            {
                continue;
            }

            if (espaco && limpo.Length > 0)
            {
                limpo.Append(' ');
            }

            espaco = false;
            if (par)
            {
                limpo.Append(c).Append(texto[++i]);
            }
            else if (c is >= '\uFB00' and <= '\uFB06')
            {
                // Letras ligadas, como o "fi" de muitos PDFs.
                limpo.Append(c.ToString().Normalize(NormalizationForm.FormKC));
            }
            else
            {
                limpo.Append(c);
            }
        }

        return limpo.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Deixa de fora também os invisíveis, como o hífen opcional e a marca de ordem.</summary>
    private static bool Serve(char c) =>
        c is not ('\uFFFE' or '\uFFFF' or '\uFFFD')
        && char.GetUnicodeCategory(c) is not (
            UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.Surrogate
            or UnicodeCategory.PrivateUse);
}
