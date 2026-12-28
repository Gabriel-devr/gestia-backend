namespace Plataforma.Infrastructure.Acesso;

public sealed class OpcoesFront
{
    /// <summary>Endereço do site, usado no link de nova senha.</summary>
    public string Url { get; set; } = "";

    public bool Valida =>
        Uri.TryCreate(Url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}

public sealed class OpcoesEmail
{
    public string Remetente { get; set; } = "";
}
