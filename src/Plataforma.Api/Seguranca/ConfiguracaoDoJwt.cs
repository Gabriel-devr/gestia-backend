using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Plataforma.Application.Acesso;
using Plataforma.Application.Comum;

namespace Plataforma.Api.Seguranca;

/// <summary>Como a API confere o token de acesso de cada pedido.</summary>
internal sealed class ConfiguracaoDoJwt(IOptions<OpcoesJwt> opcoes, IRelogio relogio)
    : IConfigureNamedOptions<JwtBearerOptions>
{
    public void Configure(string? name, JwtBearerOptions options)
    {
        // Sem isto, "sub" e "sid" chegariam com nomes longos de XML.
        options.MapInboundClaims = false;
        // O motivo da recusa não interessa a quem mandou um token inválido.
        options.IncludeErrorDetails = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            IssuerSigningKey = opcoes.Value.ChaveDeAssinatura,
            ValidateIssuerSigningKey = true,
            ValidIssuer = opcoes.Value.Emissor,
            // Só esta API emite e aceita estes tokens.
            ValidateAudience = false,
            LifetimeValidator = (_, expira, _, _) => expira is { } fim && relogio.Agora < fim,
            NameClaimType = Declaracoes.Usuario,
            RoleClaimType = Declaracoes.Papel,
        };
        options.Events = new JwtBearerEvents { OnTokenValidated = ConferirSessaoAsync };
    }

    public void Configure(JwtBearerOptions options) => Configure(Options.DefaultName, options);

    private static async Task ConferirSessaoAsync(TokenValidatedContext contexto)
    {
        var quem = contexto.Principal;
        var vale = quem.LerId(Declaracoes.Usuario) is { } usuario
            && quem.LerId(Declaracoes.Sessao) is { } sessao
            && await contexto.HttpContext.RequestServices
                .GetRequiredService<SituacaoDaSessao>()
                .ValeAsync(
                    usuario,
                    quem.LerId(Declaracoes.Organizacao),
                    sessao,
                    contexto.HttpContext.RequestAborted);
        if (!vale)
        {
            contexto.Fail("A sessão não vale mais.");
        }
    }
}
