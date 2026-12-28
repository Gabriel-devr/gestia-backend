using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace Plataforma.Tests.Apoio;

/// <summary>Um arquivo pequeno que passa pela conferência do conteúdo, e o formulário que o envia.</summary>
public sealed record ArquivoDeTeste(string Nome, string MimeType, byte[] Conteudo)
{
    public const string Pdf = "application/pdf";
    public const string Docx =
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    /// <summary>Cada PDF tem um conteúdo diferente, para nenhum ser recusado como repetido.</summary>
    public static ArquivoDeTeste NovoPdf(string nome = "norma.pdf", int? tamanho = null)
    {
        var conteudo = RandomNumberGenerator.GetBytes(tamanho ?? 64);
        "%PDF-1.7"u8.CopyTo(conteudo);
        return new(nome, Pdf, conteudo);
    }

    public static ArquivoDeTeste NovoDocx(string nome = "norma.docx") =>
        new(nome, Docx, Zip(null, "[Content_Types].xml", "word/document.xml"));

    public static byte[] Zip(string? comentario, params string[] nomes)
    {
        using var saida = new MemoryStream();
        using (var zip = new ZipArchive(saida, ZipArchiveMode.Create, leaveOpen: true))
        {
            zip.Comment = comentario ?? "";
            foreach (var nome in nomes)
            {
                using var item = zip.CreateEntry(nome).Open();
                item.Write(Encoding.UTF8.GetBytes($"<x>{Guid.NewGuid()}</x>"));
            }
        }

        return saida.ToArray();
    }

    public MultipartFormDataContent Formulario(string? titulo = "Norma", string? tipo = "Norma")
    {
        var formulario = Campos(titulo, tipo);
        var parte = new ByteArrayContent(Conteudo);
        parte.Headers.ContentType = MediaTypeHeaderValue.Parse(MimeType);
        formulario.Add(parte, "arquivo", Nome);
        return formulario;
    }

    public static MultipartFormDataContent Campos(string? titulo, string? tipo)
    {
        var formulario = new MultipartFormDataContent();
        foreach (var (nome, valor) in new[] { ("titulo", titulo), ("tipo", tipo) })
        {
            if (valor is not null)
            {
                formulario.Add(new StringContent(valor), nome);
            }
        }

        return formulario;
    }
}
