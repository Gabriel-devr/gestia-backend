using System.Text;
using Plataforma.Application.Documentos;
using Plataforma.Domain.Documentos;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Unidade;

public sealed class AssinaturaTests
{
    private static readonly byte[] Docx = ArquivoDeTeste.NovoDocx().Conteudo;

    [Fact]
    public void Pdf_comeca_pela_marca_do_formato()
    {
        Assert.True(Confere(FormatoDeArquivo.Pdf, "%PDF-1.4\n"u8.ToArray()));

        Assert.False(Confere(FormatoDeArquivo.Pdf, "%PDF"u8.ToArray()));
        Assert.False(Confere(FormatoDeArquivo.Pdf, " %PDF-1.4"u8.ToArray()));
        Assert.False(Confere(FormatoDeArquivo.Pdf, Docx));
    }

    [Fact]
    public void Docx_e_um_zip_com_o_documento_do_word()
    {
        Assert.True(Confere(FormatoDeArquivo.Docx, Docx));
        Assert.True(Confere(
            FormatoDeArquivo.Docx,
            ArquivoDeTeste.Zip(new string('c', ushort.MaxValue), "word/document.xml")));
        // Nem todo programa escreve o documento no começo.
        Assert.True(Confere(
            FormatoDeArquivo.Docx,
            ArquivoDeTeste.Zip(
                null, [.. Enumerable.Range(0, 3_000).Select(i => $"midia/{i}"), "word/document.xml"])));
    }

    [Fact]
    public void Outro_conteudo_nao_passa_por_docx()
    {
        byte[][] recusados =
        [
            "%PDF-1.4"u8.ToArray(),
            "PK\u0003\u0004"u8.ToArray(),
            ArquivoDeTeste.Zip(null),
            ArquivoDeTeste.Zip(null, "xl/workbook.xml"),
            ArquivoDeTeste.Zip(null, "word/document.xml.bak", "outra/word/document.xml"),
            [.. "PK\u0003\u0004"u8, .. Encoding.ASCII.GetBytes("word/document.xml"), .. new byte[64]],
            Docx[..^30],
            // O índice aponta para fora do arquivo.
            [.. Docx[..^6], 0xFF, 0xFF, 0xFF, 0xFF, 0, 0],
        ];

        Assert.All(recusados, c => Assert.False(Confere(FormatoDeArquivo.Docx, c)));
    }

    private static bool Confere(FormatoDeArquivo formato, byte[] conteudo) =>
        Assinatura.Confere(formato, new MemoryStream(conteudo));
}
