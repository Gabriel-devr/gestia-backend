using System.Buffers.Binary;
using Plataforma.Domain.Documentos;

namespace Plataforma.Application.Documentos;

/// <summary>Confere se o conteúdo é mesmo do formato que quem enviou diz.</summary>
public static class Assinatura
{
    private const uint InicioDoZip = 0x04034b50;
    private const uint ItemDoIndice = 0x02014b50;
    private const uint FimDoIndice = 0x06054b50;
    private const int TamanhoDoFim = 22;
    private const int TamanhoDoItem = 46;
    private const int MaiorComentario = ushort.MaxValue;

    /// <param name="conteudo">Precisa aceitar mudança de posição.</param>
    public static bool Confere(FormatoDeArquivo formato, Stream conteudo) =>
        formato == FormatoDeArquivo.Pdf ? EhPdf(conteudo) : EhDocx(conteudo);

    private static bool EhPdf(Stream conteudo)
    {
        Span<byte> inicio = stackalloc byte[5];
        return Ler(conteudo, 0, inicio) && inicio.SequenceEqual("%PDF-"u8);
    }

    /// <summary>
    /// Um DOCX é um ZIP com o texto em <c>word/document.xml</c>. Só o índice do ZIP é lido, um item por
    /// vez: nada é descompactado, e um índice enorme não enche a memória, como encheria com
    /// <c>ZipArchive</c>.
    /// </summary>
    private static bool EhDocx(Stream conteudo)
    {
        Span<byte> inicio = stackalloc byte[4];
        if (!Ler(conteudo, 0, inicio)
            || BinaryPrimitives.ReadUInt32LittleEndian(inicio) != InicioDoZip
            || AcharIndice(conteudo) is not { } posicao)
        {
            return false;
        }

        var procurado = "word/document.xml"u8;
        Span<byte> item = stackalloc byte[TamanhoDoItem];
        Span<byte> nome = stackalloc byte[procurado.Length];
        // Sem fechar, porque fecharia também o conteúdo, que é de quem chamou.
        var leitura = new BufferedStream(conteudo, 64 * 1024);
        while (Ler(leitura, posicao, item)
            && BinaryPrimitives.ReadUInt32LittleEndian(item) == ItemDoIndice)
        {
            var (tamanhoDoNome, extra, comentario) = (
                BinaryPrimitives.ReadUInt16LittleEndian(item[28..]),
                BinaryPrimitives.ReadUInt16LittleEndian(item[30..]),
                BinaryPrimitives.ReadUInt16LittleEndian(item[32..]));
            if (tamanhoDoNome == procurado.Length
                && Ler(leitura, posicao + TamanhoDoItem, nome)
                && nome.SequenceEqual(procurado))
            {
                return true;
            }

            posicao += TamanhoDoItem + tamanhoDoNome + extra + comentario;
        }

        return false;
    }

    /// <summary>O índice fica no fim do arquivo, e só um comentário opcional pode vir depois dele.</summary>
    private static long? AcharIndice(Stream conteudo)
    {
        var fim = new byte[Math.Min(conteudo.Length, TamanhoDoFim + MaiorComentario)];
        if (!Ler(conteudo, conteudo.Length - fim.Length, fim))
        {
            return null;
        }

        for (var i = fim.Length - TamanhoDoFim; i >= 0; i--)
        {
            if (BinaryPrimitives.ReadUInt32LittleEndian(fim.AsSpan(i)) == FimDoIndice)
            {
                return BinaryPrimitives.ReadUInt32LittleEndian(fim.AsSpan(i + 16));
            }
        }

        return null;
    }

    private static bool Ler(Stream conteudo, long posicao, Span<byte> destino)
    {
        if (posicao > conteudo.Length - destino.Length)
        {
            return false;
        }

        conteudo.Position = posicao;
        return conteudo.ReadAtLeast(destino, destino.Length, throwOnEndOfStream: false)
            == destino.Length;
    }
}
