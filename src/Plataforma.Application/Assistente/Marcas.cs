using System.Globalization;
using System.Text.RegularExpressions;

namespace Plataforma.Application.Assistente;

/// <summary>As marcas <c>[n]</c>, que ligam uma parte da resposta ao parágrafo que a sustenta.</summary>
public static partial class Marcas
{
    /// <summary>
    /// Troca os números dos parágrafos enviados pelos das citações, contados na ordem em que aparecem no
    /// texto. Marca de parágrafo que não foi enviado é apagada.
    /// </summary>
    /// <param name="citados">
    /// O que o modelo disse que usou. Só serve se ele esqueceu todas as marcas: aí elas vão para o fim.
    /// </param>
    /// <param name="enviados">Quantos parágrafos foram enviados, numerados a partir de 1.</param>
    /// <returns>O texto e os parágrafos citados, na ordem dos números novos.</returns>
    public static (string Texto, IReadOnlyList<int> Paragrafos) Renumerar(
        string texto, IEnumerable<int> citados, int enviados)
    {
        var paragrafos = new List<int>();
        var novo = Marca().Replace(texto, marca => Escrever(
            Parte().Matches(marca.Value).SelectMany(p => Expandir(p, enviados)))).Trim();
        return novo.Length == 0 || Marca().IsMatch(texto)
            ? (novo, paragrafos)
            : (novo + Escrever(citados), paragrafos);

        string Escrever(IEnumerable<int> numeros) => string.Concat(numeros
            .Where(n => n >= 1 && n <= enviados)
            .Distinct()
            .Select(n =>
            {
                if (!paragrafos.Contains(n))
                {
                    paragrafos.Add(n);
                }

                return $" [{paragrafos.IndexOf(n) + 1}]";
            }));
    }

    /// <summary>
    /// Impede que um "[3]" escrito no documento ou na pergunta seja lido como o número de um parágrafo.
    /// </summary>
    public static string Neutralizar(string texto) =>
        Marca().Replace(texto, m => m.Value.Replace('[', '(').Replace(']', ')'));

    /// <summary>
    /// O texto sem as marcas, para quem precisa ler os números que sobram. Uma marca que não vira citação na
    /// tela continua nele.
    /// </summary>
    public static string Retirar(string texto, int enviados)
    {
        var (novo, citados) = Renumerar(texto, [], enviados);
        return Numerada().Replace(
            novo,
            m => int.TryParse(m.Groups[1].Value, CultureInfo.InvariantCulture, out var n)
                && n >= 1 && n <= citados.Count ? " " : m.Value);
    }

    /// <summary>"1-3" vira 1, 2 e 3, também se vier como "3-1". Só até o que foi enviado.</summary>
    private static IEnumerable<int> Expandir(Match parte, int enviados)
    {
        var inicio = Ler(parte.Groups[1]);
        var fim = parte.Groups[2].Success ? Ler(parte.Groups[2]) : inicio;
        var menor = Math.Max(1, Math.Min(inicio, fim));
        var maior = Math.Min(enviados, Math.Max(inicio, fim));
        return menor <= maior ? Enumerable.Range(menor, maior - menor + 1) : [];

        // O que não cabe em um inteiro passa de qualquer quantidade enviada.
        static int Ler(Group numero) =>
            int.TryParse(numero.Value, CultureInfo.InvariantCulture, out var n) ? n : int.MaxValue;
    }

    /// <summary>Também "[1, 2]" e "[1-2]", que o modelo escreve às vezes.</summary>
    [GeneratedRegex(@"\s*\[\s*[0-9]+(?:\s*(?:[,;–-]|e)\s*[0-9]+)*\s*\]", RegexOptions.CultureInvariant)]
    private static partial Regex Marca();

    /// <summary>Do jeito que <see cref="Renumerar"/> escreve.</summary>
    [GeneratedRegex(@"\[([0-9]+)\]", RegexOptions.CultureInvariant)]
    private static partial Regex Numerada();

    /// <summary>Um número, ou os dois de um intervalo.</summary>
    [GeneratedRegex(@"([0-9]+)(?:\s*[–-]\s*([0-9]+))?", RegexOptions.CultureInvariant)]
    private static partial Regex Parte();
}
