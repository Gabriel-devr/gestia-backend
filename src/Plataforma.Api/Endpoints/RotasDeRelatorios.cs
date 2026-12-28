using Plataforma.Api.Documentacao;
using Plataforma.Api.Erros;
using Plataforma.Api.Seguranca;
using Plataforma.Application.Relatorios;

namespace Plataforma.Api.Endpoints;

/// <summary>Resumos do que uma equipe fez em um período.</summary>
internal static class RotasDeRelatorios
{
    public static void MapRelatorios(this IEndpointRouteBuilder api)
    {
        var relatorios = api.MapGroup("/equipes/{equipeId:guid}/relatorios").WithTags("Relatórios");

        relatorios.MapGet("", ListarAsync)
            .RequireAuthorization(Politicas.GestaoDaEquipe)
            .WithName("listarRelatorios")
            .WithSummary("Relatórios da equipe, sem o texto, do mais recente para o mais antigo")
            .Produces<IReadOnlyList<ResumoDeRelatorio>>()
            .ComErros(401, 403, 404);

        relatorios.MapPost("", GerarAsync)
            .RequireAuthorization(Politicas.DiretorDaEquipe)
            .RequireRateLimiting(Limites.Relatorio)
            .WithName("gerarRelatorio")
            .WithSummary("Gera o relatório do período e responde quando ele fica pronto")
            .WithDescription("Se o pedido for cancelado, nada é salvo.")
            .Produces<RelatorioDaEquipe>(StatusCodes.Status201Created)
            .ComErros(400, 401, 403, 404, 429, 503, 504);

        relatorios.MapGet("/{id:guid}", ObterAsync)
            .RequireAuthorization(Politicas.GestaoDaEquipe)
            .WithName("obterRelatorio")
            .WithSummary("Relatório completo")
            .Produces<RelatorioDaEquipe>()
            .ComErros(401, 403, 404);
    }

    private static async Task<IResult> ListarAsync(
        Guid equipeId, ConsultarRelatorios consultar, CancellationToken cancelamento) =>
        TypedResults.Ok(await consultar.ListarAsync(cancelamento));

    private static async Task<IResult> GerarAsync(
        Guid equipeId, GerarRelatorio? corpo, MontarRelatorio montar, CancellationToken cancelamento) =>
        (await montar.ExecutarAsync(corpo ?? new(null, null), cancelamento))
            .ParaResposta(relatorio => TypedResults.Created((string?)null, relatorio));

    private static async Task<IResult> ObterAsync(
        Guid equipeId, Guid id, ConsultarRelatorios consultar, CancellationToken cancelamento) =>
        (await consultar.ObterAsync(id, cancelamento)).ParaResposta();
}
