using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Plataforma.Application.Indexacao;
using Plataforma.Domain.Documentos;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis;
using UglyToad.PdfPig.DocumentLayoutAnalysis.PageSegmenter;
using UglyToad.PdfPig.DocumentLayoutAnalysis.ReadingOrderDetector;
using UglyToad.PdfPig.DocumentLayoutAnalysis.WordExtractor;
using UglyToad.PdfPig.Exceptions;

namespace Plataforma.Infrastructure.Indexacao;

/// <summary>
/// Um PDF guarda letras com posição, e não parágrafos. Eles são remontados pelo espaço entre as linhas, e os
/// títulos, pelo tamanho e pelo peso da letra.
/// </summary>
internal sealed partial class LeitorDePdf : ILeitorDeArquivo
{
    /// <summary>Quanto a letra de um título passa da do texto.</summary>
    private const double LetraMaior = 1.15;

    /// <summary>Linha que termina antes deste ponto da largura, com ponto final, fecha o parágrafo.</summary>
    private const double LinhaCurta = 0.8;

    /// <summary>Célula com mais palavras que isto é texto corrido, e a grade é só a moldura das colunas.</summary>
    private const int PalavrasPorCelula = 120;

    /// <summary>Com menos páginas, a repetição pode ser do próprio conteúdo.</summary>
    private const int PaginasParaRepetir = 3;

    /// <summary>Quanto da altura da página, em cima e embaixo, pode ser cabeçalho ou rodapé.</summary>
    private const double Margem = 0.12;

    /// <summary>Diferença de altura entre duas páginas que ainda é a mesma posição.</summary>
    private const double MesmaAltura = 3;

    /// <summary>
    /// Distância entre duas linhas, em alturas de letra, que separa parágrafos. Com pouco texto na página, o
    /// segmentador junta linhas muito afastadas, como o cabeçalho e o título. Espaço duplo chega a 2,4.
    /// </summary>
    private const double LinhaDistante = 3;

    private static readonly DocstrumBoundingBoxes Segmentador = new(
        new DocstrumBoundingBoxes.DocstrumBoundingBoxesOptions { MaxDegreeOfParallelism = 1 });

    private static readonly NearestNeighbourWordExtractor Palavras = new(
        new NearestNeighbourWordExtractor.NearestNeighbourWordExtractorOptions
        {
            MaxDegreeOfParallelism = 1,
        });

    public FormatoDeArquivo Formato => FormatoDeArquivo.Pdf;

    public void Ler(Stream arquivo, ColetorDeParagrafos coletor)
    {
        using var pdf = Abrir(arquivo);
        if (pdf.NumberOfPages > coletor.Limites.PaginasDoPdf)
        {
            throw ArquivoRecusadoException.GrandeDemais();
        }

        coletor.TotalPaginas = pdf.NumberOfPages;
        var itens = new List<Item>();
        for (var numero = 1; numero <= pdf.NumberOfPages; numero++)
        {
            coletor.ConferirTempo();
            var pagina = pdf.GetPage(numero);
            coletor.Contar(pagina.Letters.Count);
            itens.AddRange(Itens(pagina, coletor).Where(i => !EhNumeroDaPagina(i, pdf.NumberOfPages)));
        }

        var lidos = new List<(Paragrafo Paragrafo, Letra Letra)>();
        foreach (var item in SemRepetidos(itens, pdf.NumberOfPages))
        {
            if (coletor.Acrescentar(item.Pagina, item.Texto) is { } paragrafo && item.Letra is { } letra)
            {
                lidos.Add((paragrafo, letra));
            }
        }

        MarcarTitulos(lidos);
    }

    private static PdfDocument Abrir(Stream arquivo)
    {
        try
        {
            return PdfDocument.Open(
                arquivo, new ParsingOptions { UseLenientParsing = true, SkipMissingFonts = true });
        }
        catch (PdfDocumentEncryptedException)
        {
            throw ArquivoRecusadoException.ComSenha();
        }
    }

    private static IEnumerable<Item> Itens(Page pagina, ColetorDeParagrafos coletor)
    {
        var tabelas = TabelaDoPdf.Achar(pagina.Paths);
        var soltas = tabelas.Count == 0
            ? pagina.Letters
            : [.. pagina.Letters.Where(l => !tabelas.Exists(t => t.Guardar(l)))];
        var linhasPorBloco = new Dictionary<TextBlock, List<TabelaDoPdf.LinhaDaTabela>>(
            ReferenceEqualityComparer.Instance);
        foreach (var tabela in tabelas)
        {
            var linhas = tabela.Ler(LerCelula);
            if (EhTabela(linhas))
            {
                // O detector só ordena blocos de texto, e um com as mesmas letras ocupa o lugar da tabela.
                linhasPorBloco[new TextBlock([new TextLine([new Word([.. tabela.Letras])])])] = linhas;
            }
            else
            {
                soltas = [.. soltas, .. tabela.Letras];
            }
        }

        var blocos = linhasPorBloco.Keys.ToList();
        if (Palavras.GetWords(soltas).ToList() is { Count: > 0 } palavras)
        {
            blocos.AddRange(Segmentador.GetBlocks(palavras));
        }

        // O detector não aceita uma lista vazia.
        return blocos.Count == 0
            ? []
            : UnsupervisedReadingOrderDetector.Instance.Get(blocos).SelectMany(
                b => linhasPorBloco.TryGetValue(b, out var linhas)
                    ? LinhasDeTabela(linhas, pagina, coletor)
                    : Paragrafos(b, pagina));
    }

    private static bool EhTabela(List<TabelaDoPdf.LinhaDaTabela> linhas) =>
        linhas.Exists(l => l.Celulas.Count(c => c.Length > 0) > 1)
        && linhas.TrueForAll(l => l.Celulas.All(c => c.AsSpan().Count(' ') < PalavrasPorCelula));

    /// <summary>Uma célula sozinha não diz nada: a linha inteira vira um parágrafo, e nunca um título.</summary>
    private static IEnumerable<Item> LinhasDeTabela(
        List<TabelaDoPdf.LinhaDaTabela> linhas, Page pagina, ColetorDeParagrafos coletor)
    {
        foreach (var linha in linhas.Where(l => l.Celulas.Any(c => c.Length > 0)))
        {
            var texto = LinhaDeTabela.Montar(linha.Celulas);
            // Uma célula que ocupa várias linhas se repete, e o texto pode crescer além do que foi contado.
            coletor.Contar(texto.Length);
            yield return new(pagina, texto, null, linha.Topo, linha.Base);
        }
    }

    private static string LerCelula(IReadOnlyList<Letter> letras)
    {
        var texto = new StringBuilder();
        var linha = new List<Word>();
        foreach (var palavra in Palavras.GetWords(letras).OrderByDescending(Meio))
        {
            if (linha.Count > 0 && Meio(linha[0]) - Meio(palavra) > linha[0].BoundingBox.Height / 2)
            {
                Fechar();
            }

            linha.Add(palavra);
        }

        Fechar();
        return texto.ToString().Trim();

        void Fechar()
        {
            Juntar(texto, string.Join(' ', linha.OrderBy(p => p.BoundingBox.Left).Select(p => p.Text)));
            linha.Clear();
        }

        // Pela linha de base: a altura da caixa muda de "ano" para "prazo".
        static double Meio(Word palavra) => palavra.Letters[0].StartBaseLine.Y;
    }

    private static IEnumerable<Item> Paragrafos(TextBlock bloco, Page pagina)
    {
        var texto = new StringBuilder();
        Letra? atual = null;
        var terminou = false;
        var (topo, fim) = (0d, 0d);
        foreach (var linha in bloco.TextLines)
        {
            var letra = Letra.De(linha);
            if (atual is { } anterior && (terminou || !letra.Parecida(anterior)
                || fim - linha.BoundingBox.Bottom > letra.Tamanho * LinhaDistante))
            {
                yield return new(pagina, texto.ToString(), anterior, topo, fim);
                texto.Clear();
            }

            if (texto.Length == 0)
            {
                topo = linha.BoundingBox.Top;
            }

            Juntar(texto, linha.Text);
            fim = linha.BoundingBox.Bottom;
            atual = letra;
            terminou = FimDeParagrafo(linha, bloco);
        }

        if (atual is { } ultima)
        {
            yield return new(pagina, texto.ToString(), ultima, topo, fim);
        }
    }

    /// <summary>
    /// Tira o cabeçalho e o rodapé: o mesmo texto, na mesma altura da margem, na maioria das páginas. Sozinhos
    /// eles encheriam a busca de trechos iguais. O primeiro fica, porque pode trazer um dado que não está em
    /// outro lugar. Linha de tabela também fica: uma tabela longa repete linhas de verdade.
    /// </summary>
    private static List<Item> SemRepetidos(List<Item> itens, int paginas)
    {
        if (paginas < PaginasParaRepetir)
        {
            return itens;
        }

        var repetidos = new HashSet<Item>(ReferenceEqualityComparer.Instance);
        foreach (var iguais in itens.Where(i => i.NaMargem && !i.EhTabela)
            .GroupBy(i => SemNumeroDaPagina(i, paginas)))
        {
            // Quase a mesma altura: cada um comparado com o anterior da ordem.
            var grupo = new List<Item>();
            foreach (var item in iguais.OrderBy(i => i.Base))
            {
                if (grupo.Count > 0 && item.Base - grupo[^1].Base > MesmaAltura)
                {
                    Fechar(grupo);
                }

                grupo.Add(item);
            }

            Fechar(grupo);
        }

        return itens.FindAll(i => !repetidos.Contains(i));

        void Fechar(List<Item> grupo)
        {
            var em = grupo.Select(i => i.Pagina).Distinct().Count();
            if (em >= PaginasParaRepetir && em * 2 > paginas)
            {
                repetidos.UnionWith(grupo.OrderBy(i => i.Pagina).Skip(1));
            }

            grupo.Clear();
        }
    }

    /// <summary>Um parágrafo que é só o número da página, com ou sem o total.</summary>
    private static bool EhNumeroDaPagina(Item item, int paginas) =>
        !item.EhTabela
        && NumeroDaPagina().Match(item.Texto) is { Success: true } numero
        && (numero.Groups["palavra"].Success
            || (item.NaMargem && (!numero.Groups["total"].Success || Confere(numero, item, paginas))));

    /// <summary>
    /// O texto igual em todas as páginas, menos no número delas. Com a palavra "página", o número precisa
    /// acompanhar a página; sem ela, "7/9" ainda precisa contar as que faltam, porque pode ser uma data.
    /// </summary>
    private static string SemNumeroDaPagina(Item item, int paginas) =>
        NumeroNoTexto().Replace(
            item.Texto,
            numero => numero.Groups["palavra"].Success
                ? $"#{Valor(numero, "numero") - item.Pagina}#{numero.Groups["total"].Value}"
                : Confere(numero, item, paginas) ? "#" : numero.Value);

    /// <summary>O total menos o número dá as páginas que faltam, mesmo que a capa não conte.</summary>
    private static bool Confere(Match numero, Item item, int paginas) =>
        Valor(numero, "total") - Valor(numero, "numero") == paginas - item.Pagina;

    private static int Valor(Match texto, string grupo) =>
        int.Parse(texto.Groups[grupo].ValueSpan, CultureInfo.InvariantCulture);

    private static bool FimDeParagrafo(TextLine linha, TextBlock bloco) =>
        linha.BoundingBox.Right - bloco.BoundingBox.Left < bloco.BoundingBox.Width * LinhaCurta
        && linha.Text.AsSpan().TrimEnd() is [.., '.' or '!' or '?' or ':' or ';'];

    /// <summary>
    /// Desfaz a divisão de palavra no fim da linha. O hífen fica quando o que vem depois é um pronome,
    /// como em "enviá-lo".
    /// </summary>
    private static void Juntar(StringBuilder texto, string linha)
    {
        linha = linha.Trim();
        if (texto.Length > 1 && texto[^1] == '-' && char.IsLetter(texto[^2])
            && linha.Length > 0 && char.IsLower(linha[0]))
        {
            if (!Pronome().IsMatch(linha))
            {
                texto.Length--;
            }
        }
        else if (texto.Length > 0)
        {
            texto.Append(' ');
        }

        texto.Append(linha);
    }

    /// <summary>Só dá para saber no fim qual é a letra do texto corrido.</summary>
    private static void MarcarTitulos(List<(Paragrafo Paragrafo, Letra Letra)> lidos)
    {
        if (lidos.Count == 0)
        {
            return;
        }

        var corpo = lidos.GroupBy(l => l.Letra)
            .MaxBy(g => g.Sum(l => (long)l.Paragrafo.Texto.Length))!.Key;
        foreach (var (paragrafo, letra) in lidos)
        {
            var texto = paragrafo.Texto;
            paragrafo.EhTitulo = Titulos.TemNumeroDeSecao(texto)
                || (Titulos.Cabe(texto)
                    && (letra.Tamanho >= corpo.Tamanho * LetraMaior || (letra.Negrito && !corpo.Negrito)));
        }
    }

    [GeneratedRegex(
        @"^\s*(?<palavra>p[áa]g(ina|\.)?\s*)?(?<numero>[0-9]{1,4})(\s*(de|/)\s*(?<total>[0-9]{1,4}))?\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NumeroDaPagina();

    /// <summary>O número da página dentro de um texto maior, como "Norma 7 - página 2 de 5".</summary>
    [GeneratedRegex(
        @"\b(?<palavra>p[áa]g(ina|\.)?)\s*(?<numero>[0-9]{1,4})(\s*(de|/)\s*(?<total>[0-9]{1,4}))?"
            + @"|(?<![0-9])(?<numero>[0-9]{1,4})\s*/\s*(?<total>[0-9]{1,4})\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NumeroNoTexto();

    [GeneratedRegex(
        @"^(me|te|se|nos|vos|lhes?|[oa]s?|l[oa]s?|n[oa]s?)\b", RegexOptions.CultureInvariant)]
    private static partial Regex Pronome();

    /// <param name="letra">Nula em linha de tabela.</param>
    private sealed class Item(Page pagina, string texto, Letra? letra, double topo, double fim)
    {
        public int Pagina { get; } = pagina.Number;

        public string Texto { get; } = texto;

        public Letra? Letra { get; } = letra;

        public bool EhTabela => Letra is null;

        public double Base { get; } = fim;

        public bool NaMargem { get; } = topo <= pagina.Height * Margem || fim >= pagina.Height * (1 - Margem);
    }

    private readonly record struct Letra(double Tamanho, bool Negrito)
    {
        public static Letra De(TextLine linha)
        {
            var letras = linha.Words.SelectMany(p => p.Letters).ToList();
            var tamanho = letras.GroupBy(l => Math.Round(l.PointSize * 2) / 2)
                .MaxBy(g => g.Count())!.Key;
            return new Letra(tamanho, letras.TrueForAll(EhNegrito));
        }

        public bool Parecida(Letra outra) =>
            Negrito == outra.Negrito && Math.Abs(Tamanho - outra.Tamanho) <= outra.Tamanho * 0.1;

        private static bool EhNegrito(Letter letra) =>
            letra.FontDetails is { } fonte
            && (fonte.IsBold || fonte.Weight >= 600
                || fonte.Name?.Contains("bold", StringComparison.OrdinalIgnoreCase) == true);
    }
}
