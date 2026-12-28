using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Plataforma.Application.Acesso;
using Plataforma.Application.Assistente;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Documentos;
using Plataforma.Application.Indexacao;
using Plataforma.Infrastructure.Acesso;
using Plataforma.Infrastructure.Arquivos;
using Plataforma.Infrastructure.Assistente;
using Plataforma.Infrastructure.Auditoria;
using Plataforma.Infrastructure.Banco;
using Plataforma.Infrastructure.Ia;
using Plataforma.Infrastructure.Indexacao;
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

        services.AddOptions<OpcoesBanco>()
            .Bind(config.GetSection("ConnectionStrings"))
            .Validate(
                o => !string.IsNullOrWhiteSpace(o.Default),
                "ConnectionStrings__Default é obrigatória.")
            .ValidateOnStart();
        services.AddScoped<IContextoOrganizacao, ContextoOrganizacao>();
        services.TryAddScoped<IUsuarioAtual, UsuarioAusente>();
        services.AddScoped<InterceptorDeAuditoria>();
        services.AddDbContext<PlataformaDbContext>((sp, opcoes) => opcoes
            .UsarPostgres(sp.GetRequiredService<IOptions<OpcoesBanco>>().Value.Default)
            .AddInterceptors(sp.GetRequiredService<InterceptorDeAuditoria>()));
        services.AddScoped<IBanco>(sp => sp.GetRequiredService<PlataformaDbContext>());

        services.AddOptions<OpcoesSessao>()
            .Bind(config.GetSection("Sessao"))
            .Validate(
                o => o.DiasRenovacao is >= 1 and <= 30,
                "Sessao__DiasRenovacao aceita de 1 a 30.")
            .ValidateOnStart();
        services.AddOptions<OpcoesFront>()
            .Bind(config.GetSection("Front"))
            .Validate(o => o.Valida, "Front__Url é obrigatória e precisa ser um endereço http ou https.")
            .ValidateOnStart();
        services.AddOptions<OpcoesEmail>()
            .Bind(config.GetSection("Email"))
            .Validate(
                o => string.IsNullOrWhiteSpace(o.Remetente),
                "Email__Remetente precisa ficar vazia: ainda não há envio de e-mail, e o link de nova "
                    + "senha vai para o log.")
            .ValidateOnStart();
        services.AddSingleton<ISenhas, Senhas>();
        services.AddSingleton<IEnviadorEmail, EmailNoLog>();
        services.AddHostedService<EnvioDeNovaSenha>();

        services.AddArmazenamento(config);

        services.AddIa(config);
        services.AddOptions<OpcoesAssistente>()
            .Bind(config.GetSection("Assistente"))
            .Validate(
                o => o.Validas,
                "Assistente__LimiteDeDistancia aceita de 0 a 2, sem o zero, e Assistente__Prazo e "
                    + "Assistente__PrazoDoRelatorio, até 5 minutos.")
            .ValidateOnStart();
        services.AddScoped<IBuscaDeBlocos, BuscaDeBlocos>();

        services.AddOptions<OpcoesIndexacao>()
            .Bind(config.GetSection("Indexacao"))
            .Validate(
                o => o.Validas,
                "As variáveis Indexacao__ aceitam só valores maiores que zero, e o tempo de extração, no "
                    + "máximo 5 minutos.")
            .ValidateOnStart();
        services.AddSingleton<ILeitorDeArquivo, LeitorDePdf>();
        services.AddSingleton<ILeitorDeArquivo, LeitorDeDocx>();
        services.AddSingleton<IExtratorDeTexto, ExtratorDeTexto>();
        services.AddScoped<IFilaDeIndexacao, FilaDeIndexacao>();
        services.AddHostedService<IndexadorWorker>();

        return services;
    }

    internal static IServiceCollection AddIa(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<OpcoesGemini>()
            .Bind(config.GetSection("Gemini"))
            .Validate(
                o => o.UrlValida,
                "Gemini__Url precisa ser um endereço https. Só nesta máquina pode ser http.")
            .Validate(
                o => o.ApiKeyValida,
                "Gemini__ApiKey é obrigatória e não aceita espaço nem quebra de linha.")
            .Validate(
                o => OpcoesGemini.ModeloValido(o.ModeloChat),
                "Gemini__ModeloChat é obrigatória e leva só o nome do modelo.")
            .Validate(
                o => OpcoesGemini.ModeloValido(o.ModeloEmbedding),
                "Gemini__ModeloEmbedding é obrigatória e leva só o nome do modelo.")
            .Validate(o => o.PrazoDoChatValido, "Gemini__PrazoDoChat aceita até 5 minutos.")
            .ValidateOnStart();
        services.AddHttpClient<Gemini>(Gemini.Configurar).SemRastroDaChave();
        services.AddTransient<IGeradorEmbedding>(sp => sp.GetRequiredService<Gemini>());
        services.AddTransient<IClienteLlm>(sp => sp.GetRequiredService<Gemini>());
        services.AddTransient<IModelosDeIa>(sp => sp.GetRequiredService<Gemini>());
        return services;
    }

    internal static IServiceCollection AddArmazenamento(
        this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<OpcoesSupabase>()
            .Bind(config.GetSection("Supabase"))
            .Validate(
                o => o.UrlValida,
                "Supabase__Url é obrigatória e precisa ser um endereço https sem caminho. Só nesta "
                    + "máquina pode ser http.")
            .Validate(
                o => o.ServiceKeyValida,
                "Supabase__ServiceKey é obrigatória e não aceita espaço nem quebra de linha.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Bucket), "Supabase__Bucket é obrigatória.")
            .ValidateOnStart();
        services.AddHttpClient<IArmazenamento, SupabaseStorage>(SupabaseStorage.Configurar)
            .SemRastroDaChave();
        return services;
    }

    /// <summary>
    /// O registro padrão do HttpClient escreve o endereço de cada pedido, e o redirecionamento levaria a
    /// chave a outro servidor.
    /// </summary>
    private static void SemRastroDaChave(this IHttpClientBuilder cliente) => cliente
        .RemoveAllLoggers()
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
        });
}
