using Plataforma.Domain.Documentos;

namespace Plataforma.Application.Documentos;

/// <summary>Confere se o conteúdo é mesmo do formato que quem enviou diz.</summary>
public static class Assinatura
{
    /// <param name="conteudo">Precisa aceitar mudança de posição.</param>
    public static bool Confere(FormatoDeArquivo formato, Stream conteudo) =>
        formato == FormatoDeArquivo.Pdf ? EhPdf(conteudo) : EhDocx(conteudo);

    private static bool EhPdf(Stream conteudo)
    {
        Span<byte> inicio = stackalloc byte[5];
        return IndiceDoZip.Ler(conteudo, 0, inicio) && inicio.SequenceEqual("%PDF-"u8);
    }

    /// <summary>Um DOCX é um ZIP com o texto em <c>word/document.xml</c>.</summary>
    private static bool EhDocx(Stream conteudo) =>
        IndiceDoZip.Abrir(conteudo)?.Contem("word/document.xml"u8) == true;
}
