using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Equipes;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Api.Seguranca;

/// <summary>Papel exigido na equipe do endereço.</summary>
/// <param name="Admin">Se o Admin da empresa também passa, mesmo sem participar da equipe.</param>
internal sealed record PapelNaEquipe(bool Admin, params PapelEquipe[] Papeis)
    : IAuthorizationRequirement;

/// <summary>Admin, ou quem dirige ao menos uma equipe.</summary>
internal sealed record DirigirAlgumaEquipe : IAuthorizationRequirement;

/// <summary>Motivo da recusa que vira 404, e não 403.</summary>
internal sealed class EquipeNaoEncontrada(IAuthorizationHandler quem)
    : AuthorizationFailureReason(quem, "A equipe não existe ou é de outra empresa.");

/// <summary>Confere no banco, a cada pedido, o papel de quem pede na equipe do endereço.</summary>
internal sealed class AutorizacaoPorEquipe(IUsuarioAtual atual, EquipeAtual equipe)
    : AuthorizationHandler<PapelNaEquipe>
{
    /// <summary>Nome do parâmetro nas rotas de equipe.</summary>
    private const string Parametro = "equipeId";

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, PapelNaEquipe requirement)
    {
        // Sem empresa, a recusa é 403 antes de procurar a equipe: nada diz se ela existe.
        if (atual.OrganizacaoId is null)
        {
            return;
        }

        if (context.Resource is not HttpContext http
            || !Guid.TryParse(http.GetRouteValue(Parametro)?.ToString(), out var id))
        {
            throw new InvalidOperationException(
                $"A política de equipe exige o parâmetro {Parametro} no endereço da rota.");
        }

        if (!await equipe.CarregarAsync(id, http.RequestAborted))
        {
            context.Fail(new EquipeNaoEncontrada(this));
        }
        else if ((requirement.Admin && atual.Papel == PapelSistema.Admin)
            || (equipe.Papel is { } papel && requirement.Papeis.Contains(papel)))
        {
            context.Succeed(requirement);
        }
    }
}

internal sealed class AutorizacaoDeQuemDirige(IUsuarioAtual atual, IBanco banco)
    : AuthorizationHandler<DirigirAlgumaEquipe>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, DirigirAlgumaEquipe requirement)
    {
        if (atual.OrganizacaoId is null)
        {
            return;
        }

        var cancelamento = (context.Resource as HttpContext)?.RequestAborted ?? default;
        if (atual.Papel == PapelSistema.Admin
            || await banco.Direcoes().AnyAsync(d => d.UsuarioId == atual.Id, cancelamento))
        {
            context.Succeed(requirement);
        }
    }
}
