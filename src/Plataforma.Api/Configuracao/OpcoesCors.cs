namespace Plataforma.Api.Configuracao;

public sealed class OpcoesCors
{
    /// <summary>Origens separadas por vírgula. Vazio: só o site na mesma origem usa a API.</summary>
    public string Origens { get; set; } = "";

    public string[] Lista =>
        Origens.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Recusa <c>*</c>, caminho e barra no fim, que nunca bateriam com o navegador.</summary>
    public bool Valida => Lista.All(origem =>
        Uri.TryCreate(origem, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && uri.GetLeftPart(UriPartial.Authority) == origem);
}
