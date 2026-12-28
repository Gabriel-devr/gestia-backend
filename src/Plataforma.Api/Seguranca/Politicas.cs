using Microsoft.AspNetCore.Authorization;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Api.Seguranca;

/// <summary>
/// Quem passa em cada rota, pelo papel de sistema. Toda rota declara a sua política ou se diz pública.
/// </summary>
public static class Politicas
{
    /// <summary>Qualquer conta.</summary>
    public const string Logado = nameof(Logado);

    /// <summary>Só o dono da plataforma.</summary>
    public const string SuperAdmin = nameof(SuperAdmin);

    /// <summary>Qualquer conta com empresa. O SuperAdmin não tem, e por isso não alcança conteúdo.</summary>
    public const string DaEmpresa = nameof(DaEmpresa);

    public const string AdminDaEmpresa = nameof(AdminDaEmpresa);

    internal static void Configurar(AuthorizationOptions opcoes)
    {
        opcoes.AddPolicy(Logado, p => p.RequireAuthenticatedUser());
        opcoes.AddPolicy(SuperAdmin, p => p
            .RequireAuthenticatedUser()
            .RequireClaim(Declaracoes.Papel, nameof(PapelSistema.SuperAdmin)));
        opcoes.AddPolicy(DaEmpresa, p => p
            .RequireAuthenticatedUser()
            .RequireClaim(Declaracoes.Organizacao));
        opcoes.AddPolicy(AdminDaEmpresa, p => p
            .RequireAuthenticatedUser()
            .RequireClaim(Declaracoes.Organizacao)
            .RequireClaim(Declaracoes.Papel, nameof(PapelSistema.Admin)));

        // Rota que esqueceu de declarar a política exige ao menos estar logado. O que não é rota, como
        // endereço inexistente ou método errado, passa e recebe o 404 ou o 405 dele, em vez de um 401.
        opcoes.FallbackPolicy = new AuthorizationPolicyBuilder()
            .RequireAssertion(c =>
                c.User.Identity?.IsAuthenticated == true
                || (c.Resource is HttpContext http && http.GetEndpoint() is not RouteEndpoint))
            .Build();
    }
}
