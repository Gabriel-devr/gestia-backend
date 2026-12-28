using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Plataforma.Api.Configuracao;
using Plataforma.Api.Documentacao;
using Plataforma.Api.Seguranca;
using Plataforma.Application.Acesso;
using Plataforma.Application.Comum;

namespace Plataforma.Api;

public static class InjecaoDeDependencia
{
    private const long Mega = 1024 * 1024;

    // Os 20 MB do arquivo e uma folga para os outros campos do formulário.
    private const long LimiteDoCorpo = 21 * Mega;

    public static IServiceCollection AddApi(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<OpcoesCors>()
            .Bind(config.GetSection("Cors"))
            .Validate(
                o => o.Valida,
                "Cors__Origens aceita só origens http ou https separadas por vírgula, "
                    + "sem caminho nem barra no fim.")
            .ValidateOnStart();
        services.AddOptions<OpcoesProxy>()
            .Bind(config.GetSection("Proxy"))
            .Validate<IHostEnvironment>(
                (o, ambiente) => !ambiente.IsProduction() || !string.IsNullOrWhiteSpace(o.Segredo),
                "Proxy__Segredo é obrigatória em produção.")
            .ValidateOnStart();

        services.ConfigureHttpJsonOptions(o =>
        {
            // O padrão da web também aceita número entre aspas, e a documentação passaria a dizer isso.
            o.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
            o.SerializerOptions.Converters.Add(new InstanteUtcConverter());
            o.SerializerOptions.Converters.Add(new TextoConverter());
            o.SerializerOptions.Converters.Add(
                new JsonStringEnumConverter(allowIntegerValues: false));
        });
        // Sem isto, em desenvolvimento um corpo inválido viraria exceção em vez de 400.
        services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);
        services.Configure<KestrelServerOptions>(o => o.Limits.MaxRequestBodySize = LimiteDoCorpo);

        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IOptions<OpcoesCors>>((cors, origens) =>
            cors.AddDefaultPolicy(p => p
                .WithOrigins(origens.Value.Lista)
                .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
                .WithHeaders(HeaderNames.Authorization, HeaderNames.ContentType)));

        services.AddOptions<OpcoesJwt>()
            .Bind(config.GetSection("Jwt"))
            .Validate(
                o => Encoding.UTF8.GetByteCount(o.Chave) >= OpcoesJwt.BytesDaChave,
                $"Jwt__Chave é obrigatória e precisa ter ao menos {OpcoesJwt.BytesDaChave} bytes.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Emissor), "Jwt__Emissor é obrigatória.")
            .Validate(
                o => o.ExpiracaoMinutos is >= 1 and <= 480,
                "Jwt__ExpiracaoMinutos aceita de 1 a 480.")
            .ValidateOnStart();
        services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfiguracaoDoJwt>();
        services.AddSingleton<IEmissorDeToken, EmissorDeToken>();
        services.AddScoped<UsuarioDoPedido>();
        services.AddScoped<IUsuarioAtual>(sp => sp.GetRequiredService<UsuarioDoPedido>());
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddAuthorization(Politicas.Configurar);
        services.AddScoped<IAuthorizationHandler, AutorizacaoPorEquipe>();
        services.AddScoped<IAuthorizationHandler, AutorizacaoDeQuemDirige>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, RespostaDaAutorizacao>();

        services.AddOptions<OpcoesLimites>()
            .Bind(config.GetSection("Limites"))
            .Validate(o => o.Validas, "As variáveis Limites__ aceitam só números maiores que zero.")
            .ValidateOnStart();
        services.AddSingleton<LimitePorEmail>();
        services.AddRateLimiter(Limites.Configurar);

        services.AddDocumentacao();
        services.AddHealthChecks();

        return services;
    }
}
