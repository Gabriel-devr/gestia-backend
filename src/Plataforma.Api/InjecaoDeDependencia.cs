using System.Globalization;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Plataforma.Api.Configuracao;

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
            o.SerializerOptions.Converters.Add(new InstanteUtcConverter());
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

        services.AddAuthentication();
        services.AddAuthorization();
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = InformarEspera;
        });

        services.AddOpenApi();
        services.AddHealthChecks();

        return services;
    }

    private static ValueTask InformarEspera(OnRejectedContext recusa, CancellationToken _)
    {
        if (recusa.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
        {
            recusa.HttpContext.Response.Headers.RetryAfter =
                Math.Ceiling(espera.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        }

        return ValueTask.CompletedTask;
    }
}
