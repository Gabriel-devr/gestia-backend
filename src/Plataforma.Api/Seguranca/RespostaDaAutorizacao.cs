using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Plataforma.Api.Erros;
using Plataforma.Application.Equipes;

namespace Plataforma.Api.Seguranca;

/// <summary>
/// Responde 404 para equipe que não existe na empresa. O padrão do framework só sabe dar 403, e um 403
/// revelaria que a equipe existe em outra empresa.
/// </summary>
internal sealed class RespostaDaAutorizacao : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _padrao = new();

    public Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        var motivos = authorizeResult.AuthorizationFailure?.FailureReasons ?? [];
        return authorizeResult.Forbidden && motivos.OfType<EquipeNaoEncontrada>().Any()
            ? Problemas.EscreverAsync(context, Problemas.De(FalhasDeEquipe.NaoExiste))
            : _padrao.HandleAsync(next, context, policy, authorizeResult);
    }
}
