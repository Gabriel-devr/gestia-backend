using System.ComponentModel;
using Plataforma.Api.Documentacao;
using Plataforma.Api.Erros;
using Plataforma.Api.Seguranca;
using Plataforma.Application.Assistente;
using Plataforma.Application.Fontes;

namespace Plataforma.Api.Endpoints;

/// <summary>Perguntas sobre os documentos de uma equipe.</summary>
internal static class RotasDoAssistente
{
    public static void MapAssistente(this IEndpointRouteBuilder api)
    {
        var consultas = api.MapGroup("/equipes/{equipeId:guid}/consultas").WithTags("Assistente")
            .RequireAuthorization(Politicas.LeituraDaEquipe);

        consultas.MapPost("", PerguntarAsync)
            .RequireRateLimiting(Limites.Pergunta)
            .WithName("perguntar")
            .WithSummary("Pergunta ao assistente")
            .WithDescription(
                "Sem evidência, responde 201 com `encontrouEvidencia` falso e `citacoes` vazia.")
            .Produces<ConsultaDaEquipe>(StatusCodes.Status201Created)
            .ComErros(400, 401, 403, 404, 429, 503, 504);

        consultas.MapGet("", ListarAsync)
            .WithName("historicoDeConsultas")
            .WithSummary("Histórico, da mais recente para a mais antiga")
            .WithDescription("Diretor e Admin veem as da equipe; o Colaborador, só as próprias.")
            .Produces<IReadOnlyList<ConsultaDaEquipe>>()
            .ComErros(401, 403, 404);

        consultas.MapGet("/sugestoes", SugerirAsync)
            .WithName("sugestoesDePerguntas")
            .WithSummary("Perguntas sugeridas a partir dos documentos vigentes e indexados")
            .Produces<IReadOnlyList<string>>()
            .ComErros(401, 403, 404);

        consultas.MapGet("/trechos-citados", ListarCitadosAsync)
            .WithName("trechosCitados")
            .WithSummary("Trechos já citados nas consultas da própria pessoa, sem repetição")
            .Produces<IReadOnlyList<TrechoFonte>>()
            .ComErros(401, 403, 404);

        consultas.MapGet("/{id:guid}", ObterAsync)
            .WithName("obterConsulta")
            .WithSummary("Uma consulta que a pessoa vê no histórico")
            .Produces<ConsultaDaEquipe>()
            .ComErros(401, 403, 404);
    }

    private static async Task<IResult> PerguntarAsync(
        Guid equipeId, Perguntar? corpo, ResponderPergunta responder, CancellationToken cancelamento) =>
        (await responder.ExecutarAsync(corpo ?? new(null), cancelamento))
            .ParaResposta(consulta => TypedResults.Created((string?)null, consulta));

    private static async Task<IResult> ListarAsync(
        Guid equipeId, ConsultarHistorico historico, CancellationToken cancelamento) =>
        TypedResults.Ok(await historico.ListarAsync(cancelamento));

    private static async Task<IResult> SugerirAsync(
        Guid equipeId, ConsultarHistorico historico, CancellationToken cancelamento) =>
        TypedResults.Ok(await historico.SugerirAsync(cancelamento));

    private static async Task<IResult> ListarCitadosAsync(
        Guid equipeId,
        [Description("Parte do título do documento ou do conteúdo, sem diferenciar maiúsculas")]
        string? busca,
        ConsultarHistorico historico,
        CancellationToken cancelamento) =>
        TypedResults.Ok(await historico.ListarCitadosAsync(busca, cancelamento));

    private static async Task<IResult> ObterAsync(
        Guid equipeId, Guid id, ConsultarHistorico historico, CancellationToken cancelamento) =>
        (await historico.ObterAsync(id, cancelamento)).ParaResposta();
}
