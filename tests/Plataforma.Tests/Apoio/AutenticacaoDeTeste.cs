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
    public const string UsuarioId = "00000000-0000-4000-8000-0000000000a1";
    public const string EmpresaId = "00000000-0000-4000-8000-0000000000a2";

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
