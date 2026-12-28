using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Plataforma.Application.Acesso;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Documentos;
using Plataforma.Infrastructure.Acesso;
using Plataforma.Infrastructure.Arquivos;
using Plataforma.Infrastructure.Auditoria;
using Plataforma.Infrastructure.Banco;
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
        // O registro padrão do HttpClient escreve o endereço de cada pedido, e o redirecionamento levaria
        // a chave a outro servidor.
        services.AddHttpClient<IArmazenamento, SupabaseStorage>(SupabaseStorage.Configurar)
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
            });

        return services;
    }
}
