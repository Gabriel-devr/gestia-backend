using Microsoft.AspNetCore.Authorization;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Api.Seguranca;

/// <summary>
/// Quem passa em cada rota, pelo papel de sistema ou pelo papel na equipe. Toda rota declara a sua
/// política ou se diz pública.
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

    /// <summary>O Admin, ou quem dirige ao menos uma equipe.</summary>
    public const string DirecaoOuAdmin = nameof(DirecaoOuAdmin);

    // As de baixo valem para a equipe do endereço, em rotas com {equipeId}. Equipe de outra empresa
    // responde 404; da própria empresa, sem o papel exigido, 403.

    public const string DiretorDaEquipe = nameof(DiretorDaEquipe);

    /// <summary>Diretor ou Colaborador. O Admin não participa de equipe.</summary>
    public const string MembroDaEquipe = nameof(MembroDaEquipe);

    /// <summary>Diretor da equipe ou Admin.</summary>
    public const string GestaoDaEquipe = nameof(GestaoDaEquipe);

    /// <summary>Quem participa da equipe ou Admin.</summary>
    public const string LeituraDaEquipe = nameof(LeituraDaEquipe);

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
        opcoes.AddPolicy(DirecaoOuAdmin, p => p
            .RequireAuthenticatedUser()
            .RequireClaim(Declaracoes.Organizacao)
            .AddRequirements(new DirigirAlgumaEquipe()));
        NaEquipe(DiretorDaEquipe, new(Admin: false, PapelEquipe.Diretor));
        NaEquipe(MembroDaEquipe, new(Admin: false, PapelEquipe.Diretor, PapelEquipe.Colaborador));
        NaEquipe(GestaoDaEquipe, new(Admin: true, PapelEquipe.Diretor));
        NaEquipe(LeituraDaEquipe, new(Admin: true, PapelEquipe.Diretor, PapelEquipe.Colaborador));

        // Rota que esqueceu de declarar a política exige ao menos estar logado. O que não é rota, como
        // endereço inexistente ou método errado, passa e recebe o 404 ou o 405 dele, em vez de um 401.
        opcoes.FallbackPolicy = new AuthorizationPolicyBuilder()
            .RequireAssertion(c =>
                c.User.Identity?.IsAuthenticated == true
                || (c.Resource is HttpContext http && http.GetEndpoint() is not RouteEndpoint))
            .Build();

        void NaEquipe(string nome, PapelNaEquipe papel) => opcoes.AddPolicy(nome, p => p
            .RequireAuthenticatedUser()
            .RequireClaim(Declaracoes.Organizacao)
            .AddRequirements(papel));
    }
}
