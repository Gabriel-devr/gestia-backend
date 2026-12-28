using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Plataforma.Tests.Apoio;

/// <summary>Aceita qualquer pedido com <c>Authorization</c>, sempre como a mesma pessoa.</summary>
public sealed class AutenticacaoDeTeste(
    IOptionsMonitor<AuthenticationSchemeOptions> opcoes, ILoggerFactory log, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(opcoes, log, encoder)
{
    public const string Esquema = "Teste";
    public const string UsuarioId = "usuario-de-teste";
    public const string EmpresaId = "empresa-de-teste";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Request.Headers.Authorization.Count == 0)
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var identidade = new ClaimsIdentity(
            [new Claim("sub", UsuarioId), new Claim("org", EmpresaId)], Esquema);
        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identidade), Esquema)));
    }
}
