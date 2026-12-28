using Microsoft.AspNetCore.Mvc;
using Plataforma.Api.Documentacao;
using Plataforma.Api.Erros;
using Plataforma.Api.Seguranca;
using Plataforma.Application.Acesso;

namespace Plataforma.Api.Endpoints;

/// <summary>Entrada, cadastro da empresa, senha esquecida, sessão e quem está logado.</summary>
internal static class RotasDeAcesso
{
    // Folga grande para os textos destas rotas. O limite geral comporta um arquivo, e quem ainda não
    // entrou não tem por que enviar tanto.
    private const int LimiteDoCorpo = 16 * 1024;

    public static void MapAcesso(this IEndpointRouteBuilder api)
    {
        var publicas = api.MapGroup("")
            .AllowAnonymous()
            .WithMetadata(new RequestSizeLimitAttribute(LimiteDoCorpo));
        var acesso = publicas.MapGroup("").WithTags("Acesso");
        var sessao = publicas.MapGroup("/auth").WithTags("Sessão");

        acesso.MapPost("/auth/login", EntrarAsync)
            .AddEndpointFilter(LimitePorEmail.FiltrarAsync)
            .RequireRateLimiting(Limites.Login)
            .WithName("entrar")
            .WithSummary("Abre a sessão")
            .WithDescription($"Também grava o cookie `{CookieDeRenovacao.Nome}`.")
            .Produces<RespostaLogin>()
            .ComErros(400, 401, 403, 429);

        acesso.MapPost("/empresas/cadastro", CadastrarAsync)
            .RequireRateLimiting(Limites.Cadastro)
            .WithName("cadastrarEmpresa")
            .WithSummary("Cria a empresa e o seu Admin, já com a sessão aberta")
            .WithDescription($"Também grava o cookie `{CookieDeRenovacao.Nome}`.")
            .Produces<RespostaLogin>(StatusCodes.Status201Created)
            .ComErros(400, 409, 429);

        acesso.MapPost("/auth/esqueci-senha", EsqueciSenha)
            .RequireRateLimiting(Limites.EsqueciSenha)
            .WithName("esqueciSenha")
            .WithSummary("Pede o link de nova senha")
            .WithDescription("Responde 204 exista ou não o e-mail. Não vale para o SuperAdmin.")
            .Produces(StatusCodes.Status204NoContent)
            .ComErros(400, 429);

        acesso.MapPost("/auth/redefinir-senha", RedefinirSenhaAsync)
            .RequireRateLimiting(Limites.RedefinirSenha)
            .WithName("redefinirSenha")
            .WithSummary("Troca a senha pelo link recebido")
            .WithDescription(
                "Encerra as sessões da pessoa. Senha fraca traz `errors.novaSenha`; link vencido ou já "
                    + "usado responde 400 sem `errors`.")
            .Produces(StatusCodes.Status204NoContent)
            .ComErros(400, 429);

        sessao.MapPost("/renovar", RenovarAsync)
            .RequireRateLimiting(Limites.Renovar)
            .WithName("renovarSessao")
            .WithSummary("Troca o refresh token por um novo par")
            .WithDescription(
                $"Lê o cookie `{CookieDeRenovacao.Nome}` e devolve um novo, já trocado. Reusar um token "
                    + "antigo depois de 30 segundos encerra a sessão inteira. Conta desativada ou "
                    + "empresa suspensa responde 401 sem gastar o token.")
            .Produces<RespostaLogin>()
            .ComErros(401, 429);

        sessao.MapPost("/sair", SairAsync)
            .WithName("sair")
            .WithSummary("Encerra a sessão no servidor")
            .WithDescription("Responde 204 mesmo sem sessão, e apaga o cookie.")
            .Produces(StatusCodes.Status204NoContent);

        api.MapGet("/me", UsuarioAtualAsync)
            .RequireAuthorization(Politicas.Logado)
            .WithTags("Acesso")
            .WithName("usuarioAtual")
            .WithSummary("Quem está logado, com as equipes de que participa")
            .WithDescription("As equipes que a pessoa dirige vêm primeiro; depois, por nome.")
            .Produces<UsuarioAtual>()
            .ComErros(401);
    }

    private static async Task<IResult> EntrarAsync(
        Credenciais? corpo, Entrar entrar, HttpResponse resposta, CancellationToken cancelamento)
    {
        var resultado = await entrar.ExecutarAsync(corpo ?? new(null, null), cancelamento);
        return resultado.ParaResposta(sessao => TypedResults.Ok(Iniciar(resposta, sessao)));
    }

    private static async Task<IResult> CadastrarAsync(
        CadastrarEmpresa? corpo,
        CriarEmpresa criar,
        HttpResponse resposta,
        CancellationToken cancelamento)
    {
        var resultado = await criar.ExecutarAsync(corpo ?? new(null, null), cancelamento);
        return resultado.ParaResposta(
            sessao => TypedResults.Created((string?)null, Iniciar(resposta, sessao)));
    }

    private static IResult EsqueciSenha(EsqueciSenha? corpo, PedirNovaSenha pedir) =>
        pedir.Executar(corpo ?? new(null)).ParaResposta();

    private static async Task<IResult> RedefinirSenhaAsync(
        RedefinirSenhaComToken? corpo, RedefinirSenha redefinir, CancellationToken cancelamento) =>
        (await redefinir.ExecutarAsync(corpo ?? new(null, null), cancelamento)).ParaResposta();

    private static async Task<IResult> RenovarAsync(
        HttpContext http, RenovarSessao renovar, CancellationToken cancelamento)
    {
        var resultado = await renovar.ExecutarAsync(
            CookieDeRenovacao.Ler(http.Request), cancelamento);
        return resultado.ParaResposta(sessao => TypedResults.Ok(Iniciar(http.Response, sessao)));
    }

    private static async Task<IResult> SairAsync(HttpContext http, Sair sair)
    {
        // Sem cancelamento: quem fecha a página ao sair também precisa ter a sessão encerrada.
        await sair.ExecutarAsync(
            CookieDeRenovacao.Ler(http.Request),
            http.User.LerId(Declaracoes.Sessao),
            CancellationToken.None);
        CookieDeRenovacao.Apagar(http.Response);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> UsuarioAtualAsync(
        ConsultarUsuarioAtual consultar, CancellationToken cancelamento) =>
        TypedResults.Ok(await consultar.ExecutarAsync(cancelamento));

    private static RespostaLogin Iniciar(HttpResponse resposta, SessaoAberta sessao)
    {
        CookieDeRenovacao.Gravar(resposta, sessao);
        return sessao.Resposta;
    }
}
