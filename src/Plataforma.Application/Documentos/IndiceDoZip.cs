using System.Buffers.Binary;

namespace Plataforma.Application.Documentos;

/// <summary>
/// Lê o índice de um ZIP, um item por vez. Nada é descompactado, e um índice enorme não enche a memória,
/// como encheria com <c>ZipArchive</c>.
/// </summary>
public sealed class IndiceDoZip
{
    private const uint InicioDoZip = 0x04034b50;
    private const uint ItemDoIndice = 0x02014b50;
    private const uint FimDoIndice = 0x06054b50;
    private const int TamanhoDoFim = 22;
    private const int TamanhoDoItem = 46;
    private const int MaiorComentario = ushort.MaxValue;

    // Sem fechar, porque fecharia também o conteúdo, que é de quem chamou.
    private readonly BufferedStream _conteudo;
    private readonly long _inicio;
    private readonly int _declarados;

    private IndiceDoZip(BufferedStream conteudo, long inicio, int declarados)
    {
        _conteudo = conteudo;
        _inicio = inicio;
        _declarados = declarados;
    }

    /// <summary>Nulo se o conteúdo não é um ZIP.</summary>
    /// <param name="conteudo">Precisa aceitar mudança de posição.</param>
    public static IndiceDoZip? Abrir(Stream conteudo)
    {
        Span<byte> comeco = stackalloc byte[4];
        if (!Ler(conteudo, 0, comeco)
            || BinaryPrimitives.ReadUInt32LittleEndian(comeco) != InicioDoZip)
        {
            return null;
        }

        // O índice fica no fim do arquivo, e só um comentário opcional pode vir depois dele.
        var fim = new byte[Math.Min(conteudo.Length, TamanhoDoFim + MaiorComentario)];
        if (!Ler(conteudo, conteudo.Length - fim.Length, fim))
        {
            return null;
        }

        for (var i = fim.Length - TamanhoDoFim; i >= 0; i--)
        {
            if (BinaryPrimitives.ReadUInt32LittleEndian(fim.AsSpan(i)) == FimDoIndice)
            {
                return new IndiceDoZip(
                    new BufferedStream(conteudo, 64 * 1024),
                    BinaryPrimitives.ReadUInt32LittleEndian(fim.AsSpan(i + 16)),
                    BinaryPrimitives.ReadUInt16LittleEndian(fim.AsSpan(i + 10)));
            }
        }

        return null;
    }

    public bool Contem(ReadOnlySpan<byte> nome)
    {
        Span<byte> lido = stackalloc byte[nome.Length];
        foreach (var (posicao, tamanho) in Nomes())
        {
            if (tamanho == nome.Length && Ler(_conteudo, posicao, lido) && lido.SequenceEqual(nome))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Para de contar logo depois do máximo. Nulo se o índice diz ter outra quantidade, como no ZIP64: aí
    /// outro leitor poderia achar partes que não estão nesta conta.
    /// </summary>
    public int? Contar(int maximo)
    {
        var partes = Nomes().Take(maximo + 1).Count();
        return partes > maximo || partes == _declarados ? partes : null;
    }

    private IEnumerable<(long Posicao, int Tamanho)> Nomes()
    {
        var item = new byte[TamanhoDoItem];
        var posicao = _inicio;
        while (Ler(_conteudo, posicao, item)
            && BinaryPrimitives.ReadUInt32LittleEndian(item) == ItemDoIndice)
        {
            var nome = BinaryPrimitives.ReadUInt16LittleEndian(item.AsSpan(28));
            yield return (posicao + TamanhoDoItem, nome);
            posicao += TamanhoDoItem + nome
                + BinaryPrimitives.ReadUInt16LittleEndian(item.AsSpan(30))
                + BinaryPrimitives.ReadUInt16LittleEndian(item.AsSpan(32));
        }
    }

    internal static bool Ler(Stream conteudo, long posicao, Span<byte> destino)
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
