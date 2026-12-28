using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Plataforma.Tests.Apoio;

/// <summary>A API de verdade, com as rotas de <see cref="RotasDeTeste"/> e configuração falsa.</summary>
public sealed class ApiDeTeste : WebApplicationFactory<Program>
{
    public const string OrigemPermitida = "https://site.exemplo";

    /// <summary>Só satisfaz a configuração. Nada responde neste endereço.</summary>
    public const string ConexaoFalsa = "Host=127.0.0.1;Port=1;Database=nenhum;Username=ninguem";

    private readonly string _ambiente;
    private readonly (string Chave, string Valor)[] _configuracao;

    public ApiDeTeste() : this("Testes")
    {
    }

    internal ApiDeTeste(string ambiente, params (string Chave, string Valor)[] configuracao)
    {
        _ambiente = ambiente;
        _configuracao =
        [
            ("Cors:Origens", OrigemPermitida),
            ("ConnectionStrings:Default", ConexaoFalsa),
            .. configuracao,
        ];
    }

    public LogEmMemoria Log { get; } = new();

    /// <summary>
    /// A API lê o <c>.env</c> se a variável do processo indicar desenvolvimento. Os testes nunca
    /// podem alcançar a configuração real de quem os roda.
    /// </summary>
    [ModuleInitializer]
    internal static void IsolarDoAmbienteLocal() =>
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testes");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_ambiente);
        foreach (var (chave, valor) in _configuracao)
        {
            builder.UseSetting(chave, valor);
        }

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ILoggerProvider>();
            services.AddSingleton<ILoggerProvider>(Log);
            services.AddTransient<IStartupFilter, RotasDeTeste>();
            services.AddAuthentication(AutenticacaoDeTeste.Esquema)
                .AddScheme<AuthenticationSchemeOptions, AutenticacaoDeTeste>(
                    AutenticacaoDeTeste.Esquema, null);
            services.Configure<RateLimiterOptions>(o => o.AddFixedWindowLimiter(
                RotasDeTeste.LimiteDeUmPedido,
                l =>
                {
                    l.PermitLimit = 1;
                    l.Window = TimeSpan.FromMinutes(1);
                }));
        });
    }
}
