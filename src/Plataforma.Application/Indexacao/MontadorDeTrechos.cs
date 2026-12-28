using System.Text.RegularExpressions;
using Plataforma.Domain.Documentos;

namespace Plataforma.Application.Indexacao;

/// <summary>Divide o texto em trechos, que são o que uma resposta cita e a tela destaca.</summary>
public static partial class MontadorDeTrechos
{
    /// <summary>Parágrafo maior que isto é dividido por frase.</summary>
    public const int PalavrasPorParagrafo = 120;

    /// <summary>Frase menor que isto fica com a seguinte: sozinha, não diria nada.</summary>
    private const int MenorFrase = 5;

    /// <summary>Uma "palavra" sem fim, como um código colado, não pode virar um trecho sem fim.</summary>
    private const int CaracteresPorTrecho = 2_000;

    public static List<TrechoDocumento> Montar(
        Documento documento, IReadOnlyList<Paragrafo> paragrafos, DateTimeOffset agora)
    {
        var trechos = new List<TrechoDocumento>(paragrafos.Count);
        string? secao = null;
        foreach (var paragrafo in paragrafos)
        {
            if (paragrafo.EhTitulo)
            {
                secao = Titulos.Secao(paragrafo.Texto);
            }

            foreach (var texto in Dividir(paragrafo.Texto))
            {
                trechos.Add(new TrechoDocumento(
                    documento, trechos.Count + 1, paragrafo.Pagina, secao, texto, paragrafo.EhTitulo,
                    agora));
            }
        }

        return trechos;
    }

    private static IEnumerable<string> Dividir(string paragrafo)
    {
        if (paragrafo.Length <= CaracteresPorTrecho && Palavras(paragrafo) <= PalavrasPorParagrafo)
        {
            return [paragrafo];
        }

        return Frases(paragrafo).SelectMany(Cortar);
    }

    private static IEnumerable<string> Frases(string paragrafo)
    {
        var inicio = 0;
        foreach (Match fim in FimDeFrase().Matches(paragrafo))
        {
            var frase = paragrafo[inicio..fim.Index];
            if (frase.Length <= CaracteresPorTrecho
                && (Palavras(frase) < MenorFrase || Abreviacao().IsMatch(frase)))
            {
                continue;
            }

            yield return frase;
            inicio = fim.Index + fim.Length;
        }

        yield return paragrafo[inicio..];
    }

    /// <summary>Frase que ainda passa do limite, como uma lista sem ponto, é cortada entre palavras.</summary>
    private static IEnumerable<string> Cortar(string frase)
    {
        var (inicio, palavras, ultimoEspaco) = (0, 1, -1);
        for (var i = 0; i < frase.Length; i++)
        {
            if (frase[i] == ' ')
            {
                ultimoEspaco = i;
                palavras++;
            }

            if (palavras <= PalavrasPorParagrafo && i - inicio < CaracteresPorTrecho)
            {
                continue;
            }

            // Sem espaço para cortar, corta no meio, mas nunca entre as metades de um caractere.
            var fim = ultimoEspaco > inicio
                ? ultimoEspaco
                : char.IsLowSurrogate(frase[i]) ? i - 1 : i;
            yield return frase[inicio..fim];
            inicio = fim < frase.Length && frase[fim] == ' ' ? fim + 1 : fim;
            i = Math.Max(i, inicio);
            palavras = 1 + frase.AsSpan(inicio, i - inicio).Count(' ');
        }

        if (inicio < frase.Length)
        {
            yield return frase[inicio..];
        }
    }

    private static int Palavras(string texto) => texto.AsSpan().Count(' ') + 1;

    [GeneratedRegex(@"(?<=[.!?][""”’)]?)\s+(?=[""“‘(]?[\p{Lu}\d])", RegexOptions.CultureInvariant)]
    private static partial Regex FimDeFrase();

    [GeneratedRegex(
        @"(^|[\s(])(\p{L}|arts?|incs?|nº|n|núm|dra?|sra?|srs|profa?|págs?|pp|fls?|cf|ex|cia|ltda|av|obs|vol|cap|min|máx|aprox)\.$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Abreviacao();
}
