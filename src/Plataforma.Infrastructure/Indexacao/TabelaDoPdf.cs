using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Graphics;

namespace Plataforma.Infrastructure.Indexacao;

/// <summary>
/// Tabela com as linhas da grade desenhadas. O PDF não diz que há uma tabela: só as linhas mostram onde
/// uma célula acaba. Sem elas, uma tabela não se distingue de um texto em colunas.
/// </summary>
internal sealed class TabelaDoPdf
{
    /// <summary>Largura de um traço, e folga entre traços que deveriam se tocar.</summary>
    private const double Folga = 3;

    // Desenho com mais que isto não é tabela, e comparar todos os traços custaria caro.
    private const int MaximoDeTracos = 4_000;
    private const int MaximoDeCasas = 10_000;

    private readonly List<double> _xs;
    private readonly List<double> _ys;
    private readonly int[] _celulas;
    private readonly Dictionary<int, List<Letter>> _letras = [];

    private TabelaDoPdf(List<Traco> deitados, List<Traco> empe)
    {
        // As pontas entram porque muita tabela não tem as bordas de fora.
        _xs = Juntar([.. empe.Select(t => t.Onde), .. deitados.SelectMany(t => new[] { t.De, t.Ate })]);
        _ys = Juntar([.. deitados.Select(t => t.Onde), .. empe.SelectMany(t => new[] { t.De, t.Ate })]);
        _ys.Reverse();
        _celulas = Colunas < 1 || Linhas < 1 || (long)Linhas * Colunas > MaximoDeCasas
            ? []
            : UnirCasas(deitados, empe);
    }

    public PdfRectangle Limites => new(_xs[0], _ys[^1], _xs[^1], _ys[0]);

    public int Linhas => _ys.Count - 1;

    private int Colunas => _xs.Count - 1;

    /// <summary>As grades da página, das menores para as maiores, porque uma pode estar dentro de outra.</summary>
    public static List<TabelaDoPdf> Achar(IReadOnlyList<PdfPath> desenhos)
    {
        var (deitados, empe) = Tracos(desenhos);
        if (deitados.Count + empe.Count > MaximoDeTracos)
        {
            return [];
        }

        var grupos = new Grupos(deitados.Count + empe.Count);
        for (var d = 0; d < deitados.Count; d++)
        {
            for (var e = 0; e < empe.Count; e++)
            {
                if (deitados[d].Cobre(empe[e].Onde) && empe[e].Cobre(deitados[d].Onde))
                {
                    grupos.Unir(d, deitados.Count + e);
                }
            }
        }

        var empePorGrupo = empe.Select((t, i) => (Traco: t, Grupo: grupos.De(deitados.Count + i)))
            .ToLookup(t => t.Grupo, t => t.Traco);
        return [.. deitados.Select((t, i) => (Traco: t, Grupo: grupos.De(i)))
            .GroupBy(t => t.Grupo, t => t.Traco)
            .Where(g => empePorGrupo.Contains(g.Key))
            .Select(g => new TabelaDoPdf([.. g], [.. empePorGrupo[g.Key]]))
            .Where(t => t._celulas.Length > 1)
            .OrderBy(t => t.Limites.Area)];
    }

    /// <summary>Falso se a letra está fora da grade.</summary>
    public bool Guardar(Letter letra)
    {
        var x = (letra.StartBaseLine.X + letra.EndBaseLine.X) / 2;
        var y = letra.StartBaseLine.Y + (letra.PointSize * 0.3);
        var coluna = _xs.FindLastIndex(c => c <= x);
        var linha = _ys.FindLastIndex(l => l >= y);
        if (coluna < 0 || coluna >= Colunas || linha < 0 || linha >= Linhas)
        {
            return false;
        }

        var celula = _celulas[(linha * Colunas) + coluna];
        if (!_letras.TryGetValue(celula, out var letras))
        {
            _letras[celula] = letras = [];
        }

        letras.Add(letra);
        return true;
    }

    public IEnumerable<Letter> Letras => _letras.Values.SelectMany(l => l);

    /// <summary>
    /// O texto de cada célula, linha a linha. Uma célula que ocupa várias linhas aparece em todas, para cada
    /// uma fazer sentido sozinha. A vazia vem vazia, menos se a coluna inteira for assim.
    /// </summary>
    public List<LinhaDaTabela> Ler(Func<IReadOnlyList<Letter>, string> lerCelula)
    {
        var textos = _letras.ToDictionary(l => l.Key, l => lerCelula(l.Value));
        var usadas = Enumerable.Range(0, Colunas)
            .Where(c => Enumerable.Range(0, Linhas).Any(l => Texto(l, c).Length > 0))
            .ToList();
        var linhas = new List<LinhaDaTabela>();
        int[] anterior = [];
        for (var l = 0; l < Linhas; l++)
        {
            var celulas = usadas.Select(c => _celulas[(l * Colunas) + c]).Distinct().ToArray();
            if (!celulas.SequenceEqual(anterior))
            {
                linhas.Add(new(
                    [.. celulas.Select(c => textos.GetValueOrDefault(c, ""))], _ys[l], _ys[l + 1]));
            }

            anterior = celulas;
        }

        return linhas;

        string Texto(int linha, int coluna) =>
            textos.GetValueOrDefault(_celulas[(linha * Colunas) + coluna], "");
    }

    private static (List<Traco> Deitados, List<Traco> Empe) Tracos(IReadOnlyList<PdfPath> desenhos)
    {
        var (deitados, empe) = (new List<Traco>(), new List<Traco>());
        foreach (var desenho in desenhos.Where(d => d.IsFilled || d.IsStroked))
        {
            foreach (var parte in desenho)
            {
                if (parte.GetBoundingRectangle() is not { } caixa)
                {
                    continue;
                }

                if (caixa.Width <= Folga || caixa.Height <= Folga)
                {
                    // Muitos programas desenham o traço como um retângulo fino e pintado.
                    Acrescentar(caixa.BottomLeft, caixa.TopRight);
                }
                else if (desenho.IsStroked && parte.IsDrawnAsRectangle)
                {
                    Acrescentar(caixa.BottomLeft, caixa.BottomRight);
                    Acrescentar(caixa.TopLeft, caixa.TopRight);
                    Acrescentar(caixa.BottomLeft, caixa.TopLeft);
                    Acrescentar(caixa.BottomRight, caixa.TopRight);
                }
                else if (desenho.IsStroked)
                {
                    foreach (var linha in parte.Commands.OfType<PdfSubpath.Line>())
                    {
                        Acrescentar(linha.From, linha.To);
                    }
                }

                if (deitados.Count + empe.Count > MaximoDeTracos)
                {
                    return (deitados, empe);
                }
            }
        }

        return (deitados, empe);

        void Acrescentar(PdfPoint a, PdfPoint b)
        {
            var (largura, altura) = (Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
            if (altura <= Folga && largura > Folga)
            {
                deitados.Add(new((a.Y + b.Y) / 2, Math.Min(a.X, b.X), Math.Max(a.X, b.X)));
            }
            else if (largura <= Folga && altura > Folga)
            {
                empe.Add(new((a.X + b.X) / 2, Math.Min(a.Y, b.Y), Math.Max(a.Y, b.Y)));
            }
        }
    }

    /// <summary>Em ordem crescente, uma posição só para as que são quase iguais.</summary>
    private static List<double> Juntar(List<double> posicoes)
    {
        posicoes.Sort();
        var juntas = new List<double>();
        foreach (var posicao in posicoes)
        {
            if (juntas.Count == 0 || posicao - juntas[^1] > Folga)
            {
                juntas.Add(posicao);
            }
        }

        return juntas;
    }

    /// <summary>Duas casas da grade sem traço entre elas são a mesma célula.</summary>
    private int[] UnirCasas(List<Traco> deitados, List<Traco> empe)
    {
        var abaixo = new bool[Linhas * Colunas];
        var aDireita = new bool[Linhas * Colunas];
        foreach (var traco in deitados)
        {
            var linha = _ys.FindIndex(y => Math.Abs(y - traco.Onde) <= Folga) - 1;
            for (var c = 0; linha >= 0 && linha < Linhas && c < Colunas; c++)
            {
                abaixo[(linha * Colunas) + c] |= traco.Cobre((_xs[c] + _xs[c + 1]) / 2);
            }
        }

        foreach (var traco in empe)
        {
            var coluna = _xs.FindIndex(x => Math.Abs(x - traco.Onde) <= Folga) - 1;
            for (var l = 0; coluna >= 0 && coluna < Colunas && l < Linhas; l++)
            {
                aDireita[(l * Colunas) + coluna] |= traco.Cobre((_ys[l] + _ys[l + 1]) / 2);
            }
        }

        var grupos = new Grupos(Linhas * Colunas);
        for (var casa = 0; casa < abaixo.Length; casa++)
        {
            if (!abaixo[casa] && casa + Colunas < abaixo.Length)
            {
                grupos.Unir(casa, casa + Colunas);
            }

            if (!aDireita[casa] && (casa + 1) % Colunas != 0)
            {
                grupos.Unir(casa, casa + 1);
            }
        }

        return [.. Enumerable.Range(0, abaixo.Length).Select(grupos.De)];
    }

    public sealed record LinhaDaTabela(IReadOnlyList<string> Celulas, double Topo, double Base);

    /// <param name="Onde">A altura de um traço deitado, ou a distância da esquerda de um em pé.</param>
    private readonly record struct Traco(double Onde, double De, double Ate)
    {
        public bool Cobre(double ponto) => ponto >= De - Folga && ponto <= Ate + Folga;
    }

    /// <summary>Junta itens ligados entre si, mesmo que por meio de outros.</summary>
    private sealed class Grupos(int quantos)
    {
        private readonly int[] _pais = [.. Enumerable.Range(0, quantos)];

        public int De(int item)
        {
            while (_pais[item] != item)
            {
                item = _pais[item] = _pais[_pais[item]];
            }

            return item;
        }

        public void Unir(int a, int b) => _pais[De(b)] = De(a);
    }
}
