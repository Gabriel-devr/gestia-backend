using Plataforma.Api.Documentacao;
using Plataforma.Api.Erros;
using Plataforma.Api.Seguranca;
using Plataforma.Application.Acoes;
using Plataforma.Domain.Acoes;

namespace Plataforma.Api.Endpoints;

/// <summary>Ações de uma equipe, e as da pessoa em todas as equipes dela.</summary>
internal static class RotasDeAcoes
{
    public static void MapAcoes(this IEndpointRouteBuilder api)
    {
        api.MapGet("/acoes/minhas", ListarMinhasAsync).WithTags("Ações")
            .RequireAuthorization(Politicas.DaEmpresa)
            .WithName("minhasAcoes")
            .WithSummary(
                "Ações atribuídas à pessoa, em todas as equipes de que ainda participa, por prazo")
            .Produces<IReadOnlyList<AcaoDaEquipe>>()
            .ComErros(401, 403);

        var acoes = api.MapGroup("/equipes/{equipeId:guid}/acoes").WithTags("Ações");

        acoes.MapGet("", ListarAsync)
            .RequireAuthorization(Politicas.LeituraDaEquipe)
            .WithName("listarAcoes")
            .WithSummary("Ações da equipe, por prazo")
            .ComFiltro<StatusAcao>("status")
            .ComFiltro<Guid>("responsavelId")
            .Produces<IReadOnlyList<AcaoDaEquipe>>()
            .ComErros(401, 403, 404);

        acoes.MapPost("", CriarAsync)
            .RequireAuthorization(Politicas.DiretorDaEquipe)
            .WithName("criarAcao")
            .WithSummary("Cria uma ação, avulsa ou ligada a uma decisão aprovada")
            .Produces<AcaoDaEquipe>(StatusCodes.Status201Created)
            .ComErros(400, 401, 403, 404);

        acoes.MapPatch("/{id:guid}/status", AlterarStatusAsync)
            .RequireAuthorization(Politicas.MembroDaEquipe)
            .WithName("alterarStatusAcao")
            .WithSummary("Muda o status da ação")
            .WithDescription("O Diretor muda qualquer uma; o Colaborador, só as próprias.")
            .Produces<AcaoDaEquipe>()
            .ComErros(400, 401, 403, 404);
    }

    private static async Task<IResult> ListarMinhasAsync(
        ConsultarAcoes consultar, CancellationToken cancelamento) =>
        TypedResults.Ok(await consultar.ListarMinhasAsync(cancelamento));

    private static async Task<IResult> ListarAsync(
        Guid equipeId,
        string? status,
        string? responsavelId,
        ConsultarAcoes consultar,
        CancellationToken cancelamento) =>
        TypedResults.Ok(await consultar.ListarAsync(status, responsavelId, cancelamento));

    private static async Task<IResult> CriarAsync(
        Guid equipeId, CriarAcao? corpo, AbrirAcao abrir, CancellationToken cancelamento) =>
        (await abrir.ExecutarAsync(corpo ?? new(null, null, null), cancelamento))
            .ParaResposta(acao => TypedResults.Created((string?)null, acao));

    private static async Task<IResult> AlterarStatusAsync(
        Guid equipeId,
        Guid id,
        MudarStatusDaAcao? corpo,
        AlterarStatusDaAcao alterar,
        CancellationToken cancelamento) =>
        (await alterar.ExecutarAsync(id, corpo ?? new(null), cancelamento)).ParaResposta();
}
