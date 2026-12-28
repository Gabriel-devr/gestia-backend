using System.Globalization;
using System.Text;

namespace Plataforma.Infrastructure.Seed;

/// <summary>
/// Monta PDFs simples, só com texto. O escritor do PdfPig não serve: com as fontes que todo leitor já tem,
/// ele recusa letras acentuadas.
/// </summary>
public sealed class EscritorDePdf
{
    public const int Largura = 595;
    public const int Altura = 842;

    private const int ObjetosFixos = 4;

    private readonly List<StringBuilder> _paginas = [];

    public void NovaPagina() => _paginas.Add(new StringBuilder());

    /// <summary>Uma linha na página atual. A posição conta do canto de baixo, à esquerda.</summary>
    public void Escrever(string texto, double x, double y, double corpo = 11, bool negrito = false)
    {
        var escapado = texto.Replace(@"\", @"\\").Replace("(", @"\(").Replace(")", @"\)");
        _paginas[^1].Append(
            CultureInfo.InvariantCulture,
            $"BT /{(negrito ? "F2" : "F1")} {corpo} Tf {x} {y} Td ({escapado}) Tj ET\n");
    }

    public byte[] Gerar()
    {
        // A codificação que o PDF chama de WinAnsi, com um byte por letra.
        var codificacao = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;
        using var saida = new MemoryStream();
        var posicoes = new List<long>();

        Escrever("%PDF-1.4\n");
        Objeto("<< /Type /Catalog /Pages 2 0 R >>");
        var filhos = string.Join(' ', _paginas.Select((_, i) => $"{ObjetosFixos + 1 + (2 * i)} 0 R"));
        Objeto($"<< /Type /Pages /Count {_paginas.Count} /Kids [{filhos}] >>");
        foreach (var fonte in new[] { "Helvetica", "Helvetica-Bold" })
        {
            Objeto($"<< /Type /Font /Subtype /Type1 /BaseFont /{fonte} /Encoding /WinAnsiEncoding >>");
        }

        foreach (var pagina in _paginas)
        {
            Objeto(
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {Largura} {Altura}] "
                    + "/Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> "
                    + $"/Contents {posicoes.Count + 2} 0 R >>");
            Objeto($"<< /Length {pagina.Length} >>\nstream\n{pagina}\nendstream");
        }

        var indice = saida.Position;
        Escrever($"xref\n0 {posicoes.Count + 1}\n0000000000 65535 f \n");
        posicoes.ForEach(p => Escrever($"{p:D10} 00000 n \n"));
        Escrever(
            $"trailer\n<< /Size {posicoes.Count + 1} /Root 1 0 R >>\nstartxref\n{indice}\n%%EOF\n");
        return saida.ToArray();

        void Escrever(string texto) => saida.Write(codificacao.GetBytes(texto));

        void Objeto(string conteudo)
        {
            posicoes.Add(saida.Position);
            Escrever($"{posicoes.Count} 0 obj\n{conteudo}\nendobj\n");
        }
    }
}
