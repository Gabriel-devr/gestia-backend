using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Plataforma.Application.Documentos;
using Plataforma.Application.Indexacao;
using Plataforma.Infrastructure.Banco;
using Plataforma.Infrastructure.Ia;
using Plataforma.Infrastructure.Indexacao;

namespace Plataforma.Tests.Apoio;

/// <summary>A API de verdade, com as rotas de <see cref="RotasDeTeste"/> e configuração falsa.</summary>
/// <remarks>
/// Sem banco, a autenticação também é falsa. Com ele, só são trocados o relógio, o custo do hash de
/// senha e os serviços de arquivos e de IA. O worker de indexação não roda.
/// </remarks>
public sealed class ApiDeTeste : WebApplicationFactory<Program>
{
    public const string OrigemPermitida = "https://site.exemplo";
    public const string EnderecoDoSite = "https://gestia.exemplo";
    public const string ChaveDoJwt = "chave-falsa-dos-testes-com-mais-de-32-bytes";

    /// <summary>Só satisfaz a configuração. Nada responde neste endereço.</summary>
    public const string ConexaoFalsa = "Host=127.0.0.1;Port=1;Database=nenhum;Username=ninguem";

    /// <summary>O obrigatório para a API subir.</summary>
    public static readonly IReadOnlyDictionary<string, string?> ConfiguracaoMinima =
        new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = ConexaoFalsa,
            ["Jwt:Chave"] = ChaveDoJwt,
            ["Front:Url"] = EnderecoDoSite,
            // Porta sem ninguém: nenhum teste alcança um serviço de verdade.
            ["Supabase:Url"] = "http://127.0.0.1:1",
            ["Supabase:ServiceKey"] = "chave-falsa",
            ["Supabase:Bucket"] = "documentos",
            ["Gemini:Url"] = "http://127.0.0.1:1",
            ["Gemini:ApiKey"] = "chave-falsa",
            ["Gemini:ModeloChat"] = "modelo-de-chat",
            ["Gemini:ModeloEmbedding"] = "modelo-de-embedding",
        };

    // Os pedidos dos testes não têm IP e cairiam todos no mesmo limite.
    private static readonly (string, string?)[] SemLimites =
    [
        .. new[] { "Login", "LoginPorEmail", "Cadastro", "EsqueciSenha", "RedefinirSenha", "Renovar", "Pergunta", "Relatorio" }
            .Select(l => ($"Limites:{l}", (string?)"100000")),
    ];

    private readonly string _ambiente;
    private readonly bool _comBanco;
    private readonly (string Chave, string? Valor)[] _configuracao;

    public ApiDeTeste() : this("Testes")
    {
    }

    internal ApiDeTeste(string ambiente, params (string Chave, string? Valor)[] configuracao)
    {
        _ambiente = ambiente;
        _configuracao =
        [
            .. ConfiguracaoMinima.Select(c => (c.Key, c.Value)),
            ("Cors:Origens", OrigemPermitida),
            .. SemLimites,
            // Espaçados, os pedidos ao serviço de IA fariam o teste esperar.
            ("Indexacao:PedidosPorMinuto", "1000000"),
            .. configuracao,
        ];
    }

    /// <summary>Com um banco de verdade e a autenticação de produção.</summary>
    internal ApiDeTeste(
        BancoDeTeste banco, params (string Chave, string? Valor)[] configuracao)
        : this("Testes", [("ConnectionStrings:Default", banco.Conexao), .. configuracao]) =>
        _comBanco = true;

    public bool ComWorker { get; init; }

    public LogEmMemoria Log { get; } = new();

    public RelogioDeTeste Relogio { get; } = new();

    public ArmazenamentoEmMemoria Armazenamento { get; } = new();

    public IaFalsa Ia { get; } = new();

    public FalhaNoCommit Commit { get; } = new();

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
        // Vale o último valor de cada chave. Nulo devolve a API ao padrão dela.
        foreach (var chave in _configuracao.GroupBy(c => c.Chave))
        {
            if (chave.Last().Valor is { } valor)
            {
                builder.UseSetting(chave.Key, valor);
            }
        }

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ILoggerProvider>();
            services.AddSingleton<ILoggerProvider>(Log);
            services.AddTransient<IStartupFilter, RotasDeTeste>();
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Relogio));
            services.Replace(ServiceDescriptor.Singleton<IArmazenamento>(Armazenamento));
            services.Replace(ServiceDescriptor.Singleton<IGeradorEmbedding>(Ia));
            services.Replace(ServiceDescriptor.Singleton<IClienteLlm>(Ia));
            services.Replace(ServiceDescriptor.Singleton<IModelosDeIa>(Ia));
            if (!ComWorker)
            {
                // Ele pegaria documentos de outros testes. Quem testa a indexação chama o ciclo.
                services.Remove(services.Single(
                    s => s.ImplementationType == typeof(IndexadorWorker)));
            }

            services.ConfigureDbContext<PlataformaDbContext>(o => o.AddInterceptors(Commit));
            services.Configure<PasswordHasherOptions>(o => o.IterationCount = 1);
            if (!_comBanco)
            {
                services.AddAuthentication(AutenticacaoDeTeste.Esquema)
                    .AddScheme<AuthenticationSchemeOptions, AutenticacaoDeTeste>(
                        AutenticacaoDeTeste.Esquema, null);
            }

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
