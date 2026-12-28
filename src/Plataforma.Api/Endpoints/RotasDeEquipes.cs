using Plataforma.Api.Documentacao;
using Plataforma.Api.Erros;
using Plataforma.Api.Seguranca;
using Plataforma.Application.Equipes;

namespace Plataforma.Api.Endpoints;

/// <summary>Equipes da empresa e quem participa de cada uma.</summary>
internal static class RotasDeEquipes
{
    public static void MapEquipes(this IEndpointRouteBuilder api)
    {
        var equipes = api.MapGroup("/equipes").WithTags("Equipes");
        var equipe = equipes.MapGroup("/{equipeId:guid}");

        equipes.MapGet("", ListarAsync)
            .RequireAuthorization(Politicas.DirecaoOuAdmin)
            .WithName("listarEquipes")
            .WithSummary("Equipes da empresa (Admin) ou as que a pessoa dirige, por nome")
            .Produces<IReadOnlyList<EquipeResumo>>()
            .ComErros(401, 403);

        equipes.MapPost("", CriarAsync)
            .RequireAuthorization(Politicas.DirecaoOuAdmin)
            .WithName("criarEquipe")
            .WithSummary("Cria a equipe, já com os membros")
            .WithDescription(
                "Quem cria como Diretor entra dirigindo, apareça ou não em `membros`. O Admin precisa "
                    + "incluir um diretor se a empresa já tiver pessoa ativa com papel `Usuario`; sem "
                    + "nenhuma, cria a equipe vazia. Pessoa repetida em `membros` fica com o papel da "
                    + "última entrada.")
            .Produces<EquipeDetalhe>(StatusCodes.Status201Created)
            .ComErros(400, 401, 403, 409);

        equipe.MapGet("", ObterAsync)
            .RequireAuthorization(Politicas.GestaoDaEquipe)
            .WithName("obterEquipe")
            .WithSummary("Detalhe da equipe, com os membros")
            .Produces<EquipeDetalhe>()
            .ComErros(401, 403, 404);

        equipe.MapPut("", EditarAsync)
            .RequireAuthorization(Politicas.AdminDaEmpresa)
            .WithName("editarEquipe")
            .WithSummary("Edita nome e descrição")
            .Produces<EquipeDetalhe>()
            .ComErros(400, 401, 403, 404, 409);

        equipe.MapGet("/membros", ListarMembrosAsync)
            .RequireAuthorization(Politicas.GestaoDaEquipe)
            .WithName("listarMembros")
            .WithSummary("Membros atuais, com a direção primeiro e depois por nome")
            .Produces<IReadOnlyList<Membro>>()
            .ComErros(401, 403, 404);

        equipe.MapPost("/membros", AdicionarMembroAsync)
            .RequireAuthorization(Politicas.GestaoDaEquipe)
            .WithName("adicionarMembro")
            .WithSummary("Adiciona uma pessoa ou reabre o vínculo de quem saiu")
            .Produces<Membro>(StatusCodes.Status201Created)
            .ComErros(400, 401, 403, 404, 409);

        equipe.MapDelete("/membros/{usuarioId:guid}", EncerrarVinculoAsync)
            .RequireAuthorization(Politicas.GestaoDaEquipe)
            .WithName("encerrarVinculo")
            .WithSummary("Encerra o vínculo com a equipe")
            .WithDescription(
                "Responde 409 se a pessoa dirige a equipe e não sobra outro diretor com a conta ativa.")
            .Produces(StatusCodes.Status204NoContent)
            .ComErros(401, 403, 404, 409);
    }

    private static async Task<IResult> ListarAsync(
        ConsultarEquipes consultar, CancellationToken cancelamento) =>
        TypedResults.Ok(await consultar.ListarAsync(cancelamento));

    private static async Task<IResult> CriarAsync(
        CriarEquipe? corpo, FormarEquipe formar, CancellationToken cancelamento)
    {
        var resultado = await formar.ExecutarAsync(corpo ?? new(null), cancelamento);
        return resultado.ParaResposta(equipe => TypedResults.Created((string?)null, equipe));
    }

    private static async Task<IResult> ObterAsync(
        Guid equipeId,
        EquipeAtual atual,
        ConsultarEquipes consultar,
        CancellationToken cancelamento) =>
        TypedResults.Ok(await consultar.DetalharAsync(atual.Equipe, cancelamento));

    private static async Task<IResult> EditarAsync(
        Guid equipeId, EditarEquipe? corpo, AlterarEquipe alterar, CancellationToken cancelamento) =>
        (await alterar.ExecutarAsync(equipeId, corpo ?? new(null), cancelamento)).ParaResposta();

    private static async Task<IResult> ListarMembrosAsync(
        Guid equipeId,
        EquipeAtual atual,
        ConsultarEquipes consultar,
        CancellationToken cancelamento) =>
        TypedResults.Ok(await consultar.ListarMembrosAsync(atual.Equipe.Id, cancelamento));

    private static async Task<IResult> AdicionarMembroAsync(
        Guid equipeId,
        AdicionarMembro? corpo,
        IncluirMembro incluir,
        CancellationToken cancelamento)
    {
        var resultado = await incluir.ExecutarAsync(corpo ?? new(null, null), cancelamento);
        return resultado.ParaResposta(membro => TypedResults.Created((string?)null, membro));
    }

    private static async Task<IResult> EncerrarVinculoAsync(
        Guid equipeId, Guid usuarioId, EncerrarVinculo encerrar, CancellationToken cancelamento) =>
        (await encerrar.ExecutarAsync(usuarioId, cancelamento)).ParaResposta();
}
