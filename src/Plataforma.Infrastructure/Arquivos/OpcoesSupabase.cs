namespace Plataforma.Infrastructure.Arquivos;

public sealed class OpcoesSupabase
{
    /// <summary>Endereço do projeto, sem caminho.</summary>
    public string Url { get; set; } = "";

    /// <summary>Dá acesso a todos os arquivos. Nunca sai do servidor.</summary>
    public string ServiceKey { get; set; } = "";

    /// <summary>Precisa ser privado.</summary>
    public string Bucket { get; set; } = "";

    /// <summary>
    /// Dos pedidos que levam ou trazem um arquivo. Um de 20 MB cabe nele a partir de uns 3 Mbit/s.
    /// </summary>
    public TimeSpan PrazoDoEnvio { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Dos pedidos sem arquivo.</summary>
    public TimeSpan Prazo { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Sem https, a chave passaria aberta pela rede.</summary>
    public bool UrlValida =>
        Uri.TryCreate(Url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
        && uri is { AbsolutePath: "/", Query: "", Fragment: "", UserInfo: "" };

    /// <summary>
    /// Uma chave colada com espaço ou quebra de linha seria recusada só no primeiro pedido, com ela na
    /// mensagem do erro.
    /// </summary>
    public bool ServiceKeyValida =>
        ServiceKey.Length > 0 && ServiceKey.All(c => c is > ' ' and <= '~');
}
