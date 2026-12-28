using Plataforma.Domain.Documentos;

namespace Plataforma.Application.Indexacao;

/// <summary>Trechos seguidos que a busca vai comparar juntos, ainda sem o vetor.</summary>
public sealed record BlocoMontado(int OrdemInicial, int OrdemFinal, string Conteudo)
{
    /// <summary>
    /// Estimativa de um token a cada quatro caracteres. O bloco fica longe do limite do modelo, de 8.192,
    /// mesmo que ela erre por bastante.
    /// </summary>
    public int Tokens => Math.Max(1, Conteudo.Length / MontadorDeBlocos.CaracteresPorToken);
}

/// <summary>Agrupa os trechos em blocos de cerca de 800 tokens.</summary>
public static class MontadorDeBlocos
{
    public const int CaracteresPorToken = 4;
    public const int CaracteresPorBloco = 800 * CaracteresPorToken;

    /// <summary>
    /// O último trecho de um bloco abre o seguinte, para um assunto dividido entre os dois ser achado por
    /// qualquer um. Só não se repete se, com ele, o trecho novo não couber.
    /// </summary>
    public static List<BlocoMontado> Montar(IReadOnlyList<TrechoDocumento> trechos)
    {
        var blocos = new List<BlocoMontado>();
        var inicio = 0;
        while (inicio < trechos.Count)
        {
            var fim = inicio;
            var tamanho = trechos[inicio].Conteudo.Length;
            while (fim + 1 < trechos.Count && Cabe(tamanho, trechos[fim + 1]))
            {
                tamanho += 1 + trechos[++fim].Conteudo.Length;
            }

            blocos.Add(new BlocoMontado(
                trechos[inicio].Ordem,
                trechos[fim].Ordem,
                string.Join('\n', trechos.Skip(inicio).Take(fim - inicio + 1).Select(t => t.Conteudo))));
            var repete = fim > inicio && fim + 1 < trechos.Count
                && Cabe(trechos[fim].Conteudo.Length, trechos[fim + 1]);
            inicio = repete ? fim : fim + 1;
        }

        return blocos;
    }

    private static bool Cabe(int tamanho, TrechoDocumento proximo) =>
        tamanho + 1 + proximo.Conteudo.Length <= CaracteresPorBloco;
}
