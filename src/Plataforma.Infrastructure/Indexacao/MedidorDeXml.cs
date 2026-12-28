using Plataforma.Application.Indexacao;

namespace Plataforma.Infrastructure.Indexacao;

/// <summary>
/// Mede, byte a byte, o maior pedaço de XML que o leitor teria de guardar inteiro: uma tag, ou o que há
/// entre uma e outra. Dentro de comentário, CDATA e instrução, "&lt;" é só mais um caractere.
/// </summary>
internal sealed class MedidorDeXml
{
    private static readonly byte[][] Aberturas =
        ["<!--"u8.ToArray(), "<![CDATA["u8.ToArray(), "<?"u8.ToArray()];

    private static readonly byte[][] Fechos = ["-->"u8.ToArray(), "]]>"u8.ToArray(), "?>"u8.ToArray()];

    private readonly byte[] _ultimos = new byte[3];
    private readonly byte[] _marca = new byte[9];
    private int _naMarca;
    private byte[]? _fecho;
    private int _dentro;

    /// <summary>Tamanho do pedaço atual, que continua de um bloco lido para o outro.</summary>
    public int Pedaco { get; private set; }

    /// <summary>
    /// Por que a parte não pode ser lida, ou nulo se até aqui pode. É ilegível a que tem DTD, ou byte nulo:
    /// em UTF-8 ele não existe, e em outra codificação esta conta não valeria.
    /// </summary>
    public ArquivoRecusadoException? Medir(ReadOnlySpan<byte> bytes, int maximo)
    {
        foreach (var b in bytes)
        {
            if (b == 0)
            {
                return ArquivoRecusadoException.Ilegivel();
            }

            if (++Pedaco > maximo)
            {
                return ArquivoRecusadoException.GrandeDemais();
            }

            if (_fecho is not null)
            {
                Fechar(b);
            }
            else if (_naMarca > 0 || b == '<')
            {
                if (!Abrir(b))
                {
                    return ArquivoRecusadoException.Ilegivel();
                }
            }
        }

        return null;
    }

    /// <summary>Um "&lt;" só é tag se o que vem depois não abre uma das seções especiais.</summary>
    private bool Abrir(byte b)
    {
        _marca[_naMarca++] = b;
        var lido = _marca.AsSpan(0, _naMarca);
        var podeSer = false;
        for (var i = 0; i < Aberturas.Length; i++)
        {
            if (lido.SequenceEqual(Aberturas[i]))
            {
                (_fecho, _dentro, _naMarca) = (Fechos[i], 0, 0);
                return true;
            }

            podeSer |= Aberturas[i].AsSpan().StartsWith(lido);
        }

        if (podeSer)
        {
            return true;
        }

        var ehTag = lido[1] != '!';
        Pedaco = lido.Length;
        _naMarca = 0;
        return ehTag;
    }

    private void Fechar(byte b)
    {
        (_ultimos[0], _ultimos[1], _ultimos[2]) = (_ultimos[1], _ultimos[2], b);
        // O fecho não aproveita os caracteres da abertura, como em "<!-->".
        if (++_dentro >= _fecho!.Length && _ultimos.AsSpan().EndsWith(_fecho))
        {
            _fecho = null;
        }
    }
}
