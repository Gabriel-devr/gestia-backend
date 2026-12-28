namespace Plataforma.Infrastructure.Ia;

public sealed class OpcoesGemini
{
    public string Url { get; set; } = "https://generativelanguage.googleapis.com/v1beta";

    /// <summary>Gasta a cota do projeto. Nunca sai do servidor.</summary>
    public string ApiKey { get; set; } = "";

    public string ModeloChat { get; set; } = "";

    /// <summary>Trocá-lo exige indexar tudo de novo: vetores de modelos diferentes não se comparam.</summary>
    public string ModeloEmbedding { get; set; } = "";

    public TimeSpan PrazoDoEmbedding { get; set; } = TimeSpan.FromSeconds(30);

    public TimeSpan PrazoDoChat { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Sem https, a chave e os documentos passariam abertos pela rede.</summary>
    public bool UrlValida =>
        Uri.TryCreate(Url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
        && uri is { Query: "", Fragment: "", UserInfo: "" };

    /// <summary>
    /// Uma chave colada com espaço ou quebra de linha seria recusada só no primeiro pedido, com ela na
    /// mensagem do erro.
    /// </summary>
    public bool ApiKeyValida => ApiKey.Length > 0 && ApiKey.All(c => c is > ' ' and <= '~');

    /// <summary>O nome entra no endereço do pedido.</summary>
    public static bool ModeloValido(string modelo) =>
        modelo.Length > 0 && modelo.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.' or '_');
}
