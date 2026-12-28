using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Plataforma.Application.Acesso;
using Plataforma.Application.Acoes;
using Plataforma.Application.Assistente;
using Plataforma.Application.Decisoes;
using Plataforma.Application.Documentos;
using Plataforma.Application.Empresas;
using Plataforma.Application.Equipes;
using Plataforma.Application.Fontes;
using Plataforma.Application.Indexacao;
using Plataforma.Application.Paineis;
using Plataforma.Application.Relatorios;
using Plataforma.Application.Usuarios;

namespace Plataforma.Application;

public static class InjecaoDeDependencia
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<IValidator<Credenciais>, ValidadorDeCredenciais>();
        services.AddSingleton<IValidator<CadastrarEmpresa>, ValidadorDeCadastro>();
        services.AddSingleton<IValidator<EsqueciSenha>, ValidadorDeEsqueciSenha>();
        services.AddSingleton<IValidator<RedefinirSenhaComToken>, ValidadorDeRedefinirSenha>();
        services.AddSingleton<IValidator<CriarEquipe>, ValidadorDeCriarEquipe>();
        services.AddSingleton<IValidator<EditarEquipe>, ValidadorDeEditarEquipe>();
        services.AddSingleton<IValidator<CadastrarMembro>, ValidadorDeCadastrarMembro>();
        services.AddSingleton<IValidator<TrocarSenha>, ValidadorDeTrocarSenha>();
        services.AddSingleton<IValidator<MudarSituacao>, ValidadorDeMudarSituacao>();
        services.AddSingleton<IValidator<EnvioDeDocumento>, ValidadorDeEnvio>();
        services.AddSingleton<IValidator<MudarStatusDoDocumento>, ValidadorDeStatusDoDocumento>();
        services.AddSingleton<IValidator<Perguntar>, ValidadorDePergunta>();
        services.AddSingleton<IValidator<AprovarDecisao>, ValidadorDeAprovacao>();
        services.AddSingleton<IValidator<RejeitarDecisao>, ValidadorDeRejeicao>();
        services.AddSingleton<IValidator<MudarStatusDaAcao>, ValidadorDeStatusDaAcao>();
        services.AddSingleton<IValidator<MudarStatusDaEmpresa>, ValidadorDeStatusDaEmpresa>();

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
        services.AddScoped<LimparSessoes>();
        services.AddScoped<ConsultarUsuarioAtual>();

        services.AddScoped<EquipeAtual>();
        services.AddScoped<ConsultarEquipes>();
        services.AddScoped<FormarEquipe>();
        services.AddScoped<AlterarEquipe>();
        services.AddScoped<IncluirMembro>();
        services.AddScoped<EncerrarVinculo>();

        services.AddScoped<ConsultarPessoas>();
        services.AddScoped<CadastrarPessoa>();
        services.AddScoped<TrocarSenhaDeOutro>();
        services.AddScoped<AlterarSituacao>();

        services.AddScoped<ConsultarDocumentos>();
        services.AddScoped<ReceberDocumento>();
        services.AddScoped<AlterarStatusDoDocumento>();

        services.AddSingleton<NovaTentativa>();
        services.AddSingleton<PausaDaFila>();
        services.AddSingleton<RitmoDaIndexacao>();
        services.AddSingleton<CicloDeIndexacao>();
        services.AddScoped<IndexarDocumento>();
        services.AddScoped<SugerirPerguntas>();

        services.AddScoped<MontarFontes>();
        services.AddScoped<ConsultarHistorico>();
        services.AddScoped<RedigirResposta>();
        services.AddScoped<ResponderPergunta>();

        services.AddScoped<ConsultarDecisoes>();
        services.AddScoped<RegistrarProposta>();
        services.AddScoped<AvaliarDecisao>();
        services.AddScoped<ConsultarAcoes>();
        services.AddScoped<AbrirAcao>();
        services.AddScoped<AlterarStatusDaAcao>();
        services.AddScoped<MontarPaineis>();

        services.AddScoped<ConsultarRelatorios>();
        services.AddScoped<LerPeriodo>();
        services.AddScoped<RedigirRelatorio>();
        services.AddScoped<MontarRelatorio>();

        services.AddScoped<ConsultarEmpresas>();
        services.AddScoped<AlterarStatusDaEmpresa>();
        return services;
    }
}
