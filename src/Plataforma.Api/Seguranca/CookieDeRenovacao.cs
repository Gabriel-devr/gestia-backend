using Plataforma.Application.Acesso;

namespace Plataforma.Api.Seguranca;

/// <summary>
/// Leva o token de renovação. O JavaScript da página não o lê, e o navegador só o manda às rotas de
/// sessão, a partir do próprio site.
/// </summary>
public static class CookieDeRenovacao
{
    public const string Nome = "gestia.renovacao";

    public static string? Ler(HttpRequest pedido) => pedido.Cookies[Nome];

    public static void Gravar(HttpResponse resposta, SessaoAberta sessao) =>
        resposta.Cookies.Append(
            Nome, sessao.TokenDeRenovacao, Opcoes(sessao.ValidadeDaRenovacao));

    public static void Apagar(HttpResponse resposta) =>
        resposta.Cookies.Delete(Nome, Opcoes(validade: null));

    private static CookieOptions Opcoes(TimeSpan? validade) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/api/auth",
        MaxAge = validade,
    };
}
