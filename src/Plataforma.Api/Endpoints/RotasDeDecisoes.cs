using Plataforma.Api.Documentacao;
using Plataforma.Api.Erros;
using Plataforma.Api.Seguranca;
using Plataforma.Application.Decisoes;
using Plataforma.Domain.Decisoes;

namespace Plataforma.Api.Endpoints;

/// <summary>Decisões propostas em uma equipe e a avaliação delas.</summary>
internal static class RotasDeDecisoes
{
    public static void MapDecisoes(this IEndpointRouteBuilder api)
    {
        var decisoes = api.MapGroup("/equipes/{equipeId:guid}/decisoes").WithTags("Decisões");

        decisoes.MapGet("", ListarAsync)
            .RequireAuthorization(Politicas.LeituraDaEquipe)
            .WithName("listarDecisoes")
            .WithSummary("Decisões da equipe, da mais recente para a mais antiga")
            .ComFiltro<StatusDecisao>("status")
            .ComFiltro<Guid>("propostaPorId")
            .Produces<IReadOnlyList<DecisaoDaEquipe>>()
            .ComErros(401, 403, 404);

        decisoes.MapPost("", ProporAsync)
            .RequireAuthorization(Politicas.MembroDaEquipe)
            .WithName("proporDecisao")
            .WithSummary("Propõe uma decisão, que nasce em AguardandoAprovacao")
            .Produces<DecisaoDaEquipe>(StatusCodes.Status201Created)
            .ComErros(400, 401, 403, 404);

        decisoes.MapGet("/{id:guid}", ObterAsync)
            .RequireAuthorization(Politicas.LeituraDaEquipe)
            .WithName("obterDecisao")
            .WithSummary("Detalhe da decisão")
            .Produces<DecisaoDaEquipe>()
            .ComErros(401, 403, 404);

        decisoes.MapPost("/{id:guid}/aprovar", AprovarAsync)
            .RequireAuthorization(Politicas.DiretorDaEquipe)
            .WithName("aprovarDecisao")
            .WithSummary("Aprova a decisão")
            .WithDescription("Quem propôs não avalia, e cada decisão é avaliada uma vez só.")
            .Produces<DecisaoDaEquipe>()
            .ComErros(400, 401, 403, 404, 409);

        decisoes.MapPost("/{id:guid}/rejeitar", RejeitarAsync)
            .RequireAuthorization(Politicas.DiretorDaEquipe)
            .WithName("rejeitarDecisao")
            .WithSummary("Rejeita a decisão, com o motivo")
            .WithDescription("Quem propôs não avalia, e cada decisão é avaliada uma vez só.")
            .Produces<DecisaoDaEquipe>()
            .ComErros(400, 401, 403, 404, 409);
    }

    private static async Task<IResult> ListarAsync(
        Guid equipeId,
        string? status,
        string? propostaPorId,
        ConsultarDecisoes consultar,
        CancellationToken cancelamento) =>
        TypedResults.Ok(await consultar.ListarAsync(status, propostaPorId, cancelamento));

    private static async Task<IResult> ProporAsync(
        Guid equipeId, ProporDecisao? corpo, RegistrarProposta propor, CancellationToken cancelamento) =>
        (await propor.ExecutarAsync(corpo ?? new(null, null, null), cancelamento))
            .ParaResposta(decisao => TypedResults.Created((string?)null, decisao));

    private static async Task<IResult> ObterAsync(
        Guid equipeId, Guid id, ConsultarDecisoes consultar, CancellationToken cancelamento) =>
        (await consultar.ObterAsync(id, cancelamento)).ParaResposta();

    private static async Task<IResult> AprovarAsync(
        Guid equipeId,
        Guid id,
        AprovarDecisao? corpo,
        AvaliarDecisao avaliar,
        CancellationToken cancelamento) =>
        (await avaliar.AprovarAsync(id, corpo ?? new(), cancelamento)).ParaResposta();

    private static async Task<IResult> RejeitarAsync(
        Guid equipeId,
        Guid id,
        RejeitarDecisao? corpo,
        AvaliarDecisao avaliar,
        CancellationToken cancelamento) =>
        (await avaliar.RejeitarAsync(id, corpo ?? new(null), cancelamento)).ParaResposta();
}
