using Microsoft.AspNetCore.Mvc;
using Plataforma.Api.Documentacao;
using Plataforma.Api.Erros;
using Plataforma.Api.Seguranca;
using Plataforma.Application.Documentos;

namespace Plataforma.Api.Endpoints;

/// <summary>Documentos de uma equipe.</summary>
internal static class RotasDeDocumentos
{
    public static void MapDocumentos(this IEndpointRouteBuilder api)
    {
        var documentos = api.MapGroup("/equipes/{equipeId:guid}/documentos").WithTags("Documentos");
        var documento = documentos.MapGroup("/{id:guid}");

        documentos.MapGet("", ListarAsync)
            .RequireAuthorization(Politicas.LeituraDaEquipe)
            .WithName("listarDocumentos")
            .WithSummary("Documentos da equipe, do mais recente ao mais antigo")
            .Produces<IReadOnlyList<DocumentoDaEquipe>>()
            .ComErros(401, 403, 404);

        documentos.MapPost("", EnviarAsync)
            .RequireAuthorization(Politicas.GestaoDaEquipe)
            .WithName("enviarDocumento")
            .WithSummary("Envia um documento, que entra na fila de indexação")
            .Produces<DocumentoDaEquipe>(StatusCodes.Status202Accepted)
            .ComErros(400, 401, 403, 404, 409, 503, 504)
            .ComArquivo();

        documento.MapPost("/substituir", SubstituirAsync)
            .RequireAuthorization(Politicas.GestaoDaEquipe)
            .WithName("substituirDocumento")
            .WithSummary("Envia a nova versão de um documento vigente")
            .Produces<DocumentoDaEquipe>(StatusCodes.Status202Accepted)
            .ComErros(400, 401, 403, 404, 409, 503, 504)
            .ComArquivo();

        documento.MapPatch("/status", AlterarStatusAsync)
            .RequireAuthorization(Politicas.GestaoDaEquipe)
            .WithName("alterarStatusDocumento")
            .WithSummary("Alterna entre Vigente e Revogado")
            .Produces<DocumentoDaEquipe>()
            .ComErros(400, 401, 403, 404, 409);

        documento.MapGet("/arquivo", CriarLinkAsync)
            .RequireAuthorization(Politicas.LeituraDaEquipe)
            .WithName("linkDoArquivo")
            .WithSummary("Link temporário para abrir o arquivo")
            .WithDescription(
                "O link vale por 5 minutos e abre o arquivo sem outra credencial. O PDF abre no "
                    + "navegador; o DOCX é baixado com o nome original.")
            .Produces<ArquivoDocumento>()
            .ComErros(401, 403, 404, 503, 504);
    }

    private static async Task<IResult> ListarAsync(
        Guid equipeId, ConsultarDocumentos consultar, CancellationToken cancelamento) =>
        TypedResults.Ok(await consultar.ListarAsync(cancelamento));

    private static async Task<IResult> EnviarAsync(
        Guid equipeId,
        [AsParameters] FormularioDeEnvio formulario,
        ReceberDocumento receber,
        CancellationToken cancelamento) =>
        formulario.TemCaractereNulo
            ? TypedResults.BadRequest()
            : (await receber.EnviarAsync(formulario.ParaEnvio(), cancelamento))
                .ParaResposta(Aceito);

    private static async Task<IResult> SubstituirAsync(
        Guid equipeId,
        Guid id,
        [AsParameters] FormularioDeEnvio formulario,
        ReceberDocumento receber,
        CancellationToken cancelamento) =>
        formulario.TemCaractereNulo
            ? TypedResults.BadRequest()
            : (await receber.SubstituirAsync(id, formulario.ParaEnvio(), cancelamento))
                .ParaResposta(Aceito);

    private static async Task<IResult> AlterarStatusAsync(
        Guid equipeId,
        Guid id,
        MudarStatusDoDocumento? corpo,
        AlterarStatusDoDocumento alterar,
        CancellationToken cancelamento) =>
        (await alterar.ExecutarAsync(id, corpo ?? new(null), cancelamento)).ParaResposta();

    private static async Task<IResult> CriarLinkAsync(
        Guid equipeId, Guid id, ConsultarDocumentos consultar, CancellationToken cancelamento) =>
        (await consultar.CriarLinkAsync(id, cancelamento)).ParaResposta();

    private static IResult Aceito(DocumentoDaEquipe documento) =>
        TypedResults.Accepted((string?)null, documento);

    /// <summary>Opcionais para a falta deles virar a mensagem do campo.</summary>
    internal sealed record FormularioDeEnvio(
        [FromForm(Name = "arquivo")] IFormFile? Arquivo,
        [FromForm(Name = "titulo")] string? Titulo,
        [FromForm(Name = "tipo")] string? Tipo)
    {
        /// <summary>O PostgreSQL não o guarda. No JSON, quem o recusa é a leitura do texto.</summary>
        public bool TemCaractereNulo =>
            Titulo?.Contains('\0') == true || Arquivo?.FileName.Contains('\0') == true;

        public EnvioDeDocumento ParaEnvio() => new(
            Arquivo is null
                ? null
                : new(Arquivo.FileName, Arquivo.ContentType, Arquivo.Length, Arquivo.OpenReadStream),
            Titulo,
            Tipo);
    }
}
