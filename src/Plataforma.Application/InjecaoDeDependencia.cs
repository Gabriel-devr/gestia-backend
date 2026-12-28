using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Plataforma.Application.Acesso;

namespace Plataforma.Application;

public static class InjecaoDeDependencia
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<IValidator<Credenciais>, ValidadorDeCredenciais>();
        services.AddSingleton<IValidator<CadastrarEmpresa>, ValidadorDeCadastro>();
        services.AddSingleton<IValidator<EsqueciSenha>, ValidadorDeEsqueciSenha>();
        services.AddSingleton<IValidator<RedefinirSenhaComToken>, ValidadorDeRedefinirSenha>();

        services.AddSingleton<CacheDeSessoes>();
        services.AddSingleton<PedidosDeNovaSenha>();
        services.AddScoped<SituacaoDaSessao>();
        services.AddScoped<Sessoes>();
        services.AddScoped<Entrar>();
        services.AddScoped<CriarEmpresa>();
        services.AddScoped<PedirNovaSenha>();
        services.AddScoped<EnviarLinkDeNovaSenha>();
        services.AddScoped<RedefinirSenha>();
        services.AddScoped<RenovarSessao>();
        services.AddScoped<Sair>();
        services.AddScoped<ConsultarUsuarioAtual>();
        return services;
    }
}
