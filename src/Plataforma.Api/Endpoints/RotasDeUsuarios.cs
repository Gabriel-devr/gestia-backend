using Plataforma.Api.Documentacao;
using Plataforma.Api.Erros;
using Plataforma.Api.Seguranca;
using Plataforma.Application.Usuarios;

namespace Plataforma.Api.Endpoints;

/// <summary>Pessoas da empresa: lista, cadastro, senha e situação da conta.</summary>
internal static class RotasDeUsuarios
{
    public static void MapUsuarios(this IEndpointRouteBuilder api)
    {
        var usuarios = api.MapGroup("/usuarios").WithTags("Usuários");

        usuarios.MapGet("", ListarAsync)
            .RequireAuthorization(Politicas.AdminDaEmpresa)
            .WithName("listarUsuarios")
            .WithSummary("Pessoas da empresa, por nome")
            .WithDescription("Inclui as desativadas e o próprio Admin.")
            .Produces<IReadOnlyList<UsuarioDaEmpresa>>()
            .ComErros(401, 403);

        usuarios.MapPost("", CadastrarAsync)
            .RequireAuthorization(Politicas.DirecaoOuAdmin)
            .WithName("cadastrarPessoa")
            .WithSummary("Cria a conta de uma pessoa, já em uma equipe")
            .WithDescription("O Diretor só cadastra nas equipes que dirige.")
            .Produces<UsuarioDaEmpresa>(StatusCodes.Status201Created)
            .ComErros(400, 401, 403, 404, 409);

        usuarios.MapGet("/opcoes", ListarOpcoesAsync)
            .RequireAuthorization(Politicas.DirecaoOuAdmin)
            .WithName("opcoesDePessoas")
            .WithSummary("Pessoas ativas que podem entrar em uma equipe, por nome")
            .WithDescription("Não inclui o Admin.")
            .Produces<IReadOnlyList<PessoaDaEmpresa>>()
            .ComErros(401, 403);

        usuarios.MapPatch("/{id:guid}/status", AlterarStatusAsync)
            .RequireAuthorization(Politicas.AdminDaEmpresa)
            .WithName("alterarStatusPessoa")
            .WithSummary("Ativa ou desativa a conta")
            .WithDescription("Desativar encerra as sessões da pessoa na hora.")
            .Produces<UsuarioDaEmpresa>()
            .ComErros(400, 401, 403, 404, 409);

        usuarios.MapPatch("/{id:guid}/senha", RedefinirSenhaAsync)
            .RequireAuthorization(Politicas.DaEmpresa)
            .WithName("redefinirSenhaDeOutro")
            .WithSummary("Redefine a senha de outra pessoa")
            .WithDescription(
                "O Admin alcança a empresa toda. O Diretor, só colaboradores das equipes que dirige que "
                    + "não dirijam nenhuma. Encerra as sessões da pessoa.")
            .Produces(StatusCodes.Status204NoContent)
            .ComErros(400, 401, 403, 404, 409);
    }

    private static async Task<IResult> ListarAsync(
        ConsultarPessoas consultar, CancellationToken cancelamento) =>
        TypedResults.Ok(await consultar.ListarAsync(cancelamento));

    private static async Task<IResult> ListarOpcoesAsync(
        ConsultarPessoas consultar, CancellationToken cancelamento) =>
        TypedResults.Ok(await consultar.ListarOpcoesAsync(cancelamento));

    private static async Task<IResult> CadastrarAsync(
        CadastrarMembro? corpo, CadastrarPessoa cadastrar, CancellationToken cancelamento)
    {
        var resultado = await cadastrar.ExecutarAsync(
            corpo ?? new(null, null, null, null, null), cancelamento);
        return resultado.ParaResposta(pessoa => TypedResults.Created((string?)null, pessoa));
    }

    private static async Task<IResult> AlterarStatusAsync(
        Guid id, MudarSituacao? corpo, AlterarSituacao alterar, CancellationToken cancelamento) =>
        (await alterar.ExecutarAsync(id, corpo ?? new(null), cancelamento)).ParaResposta();

    private static async Task<IResult> RedefinirSenhaAsync(
        Guid id, TrocarSenha? corpo, TrocarSenhaDeOutro trocar, CancellationToken cancelamento) =>
        (await trocar.ExecutarAsync(id, corpo ?? new(null), cancelamento)).ParaResposta();
}
