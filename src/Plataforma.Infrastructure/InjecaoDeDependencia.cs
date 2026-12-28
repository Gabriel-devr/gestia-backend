using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Plataforma.Application.Comum;
using Plataforma.Infrastructure.Tempo;

namespace Plataforma.Infrastructure;

public static class InjecaoDeDependencia
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration config)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IRelogio, Relogio>();
        services.AddOptions<OpcoesRelogio>()
            .Bind(config)
            .Validate(
                o => TimeZoneInfo.TryFindSystemTimeZoneById(o.FusoEmUso, out _),
                "Fuso não é um fuso horário conhecido. Exemplo: America/Sao_Paulo.")
            .ValidateOnStart();

        return services;
    }
}
