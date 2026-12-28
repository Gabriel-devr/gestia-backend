using System.IO.Compression;
using System.Text;

namespace Plataforma.Tests.Apoio;

/// <summary>DOCX de verdade, montado parte a parte para o teste poder escrever qualquer XML.</summary>
public static class DocxDeTeste
{
    public const string Word = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private const string Compatibilidade = "http://schemas.openxmlformats.org/markup-compatibility/2006";
    private const string Tipos =
        "application/vnd.openxmlformats-officedocument.wordprocessingml";
    private const string Vinculos =
        "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    private const string Estilos = $"""
        <w:styles xmlns:w="{Word}">
          <w:style w:type="paragraph" w:styleId="Ttulo1"><w:name w:val="heading 1"/></w:style>
          <w:style w:type="paragraph" w:styleId="DaCasa"><w:name w:val="Da casa"/><w:basedOn w:val="Ttulo1"/></w:style>
          <w:style w:type="paragraph" w:styleId="Sumrio1"><w:name w:val="toc 1"/></w:style>
          <w:style w:type="paragraph" w:styleId="Volta"><w:name w:val="Volta"/><w:basedOn w:val="Volta"/></w:style>
        </w:styles>
        """;

    public static byte[] Criar(string corpo) => Empacotar(DocumentoDe(corpo));

    public static string DocumentoDe(string corpo) =>
        $"""<w:document xmlns:w="{Word}" xmlns:mc="{Compatibilidade}"><w:body>{corpo}</w:body></w:document>""";

    /// <param name="documento">O XML inteiro da parte principal.</param>
    public static byte[] Empacotar(
        string documento, params (string Nome, Action<Stream> Escrever)[] extras)
    {
        using var saida = new MemoryStream();
        using (var zip = new ZipArchive(saida, ZipArchiveMode.Create, leaveOpen: true))
        {
            Parte("[Content_Types].xml", $"""
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Default Extension="xml" ContentType="application/xml"/>
                  <Default Extension="bin" ContentType="application/octet-stream"/>
                  <Override PartName="/word/document.xml" ContentType="{Tipos}.document.main+xml"/>
                  <Override PartName="/word/styles.xml" ContentType="{Tipos}.styles+xml"/>
                </Types>
                """);
            Parte("_rels/.rels", Vinculo("officeDocument", "word/document.xml"));
            Parte("word/document.xml", documento);
            Parte("word/_rels/document.xml.rels", Vinculo("styles", "styles.xml"));
            Parte("word/styles.xml", Estilos);
            foreach (var (nome, escrever) in extras)
            {
                using var item = zip.CreateEntry(nome, CompressionLevel.Fastest).Open();
                escrever(item);
            }

            void Parte(string nome, string xml)
            {
                if (extras.Any(e => e.Nome == nome))
                {
                    return;
                }

                using var item = zip.CreateEntry(nome).Open();
                item.Write(Encoding.UTF8.GetBytes(xml));
            }
        }

        return saida.ToArray();
    }

    /// <param name="formato">XML das propriedades do parágrafo.</param>
    public static string Paragrafo(string texto, string formato = "") =>
        $"""<w:p><w:pPr>{formato}</w:pPr><w:r><w:t xml:space="preserve">{texto}</w:t></w:r></w:p>""";

    public static string Titulo(string texto) =>
        Paragrafo(texto, """<w:pStyle w:val="Ttulo1"/>""");

    private static string Vinculo(string tipo, string destino) => $"""
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
          <Relationship Id="rId1" Type="{Vinculos}/{tipo}" Target="{destino}"/>
        </Relationships>
        """;
}
