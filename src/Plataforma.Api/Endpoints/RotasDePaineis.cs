using Plataforma.Api.Documentacao;
using Plataforma.Api.Seguranca;
using Plataforma.Application.Paineis;

namespace Plataforma.Api.Endpoints;

/// <summary>Resumos para quem dirige uma equipe e para o Admin.</summary>
internal static class RotasDePaineis
{
    public static void MapPaineis(this IEndpointRouteBuilder api)
    {
        api.MapGet("/equipes/{equipeId:guid}/painel", VerDaEquipeAsync).WithTags("Painéis")
            .RequireAuthorization(Politicas.DiretorDaEquipe)
            .WithName("painelDaEquipe")
            .WithSummary("Pendências da equipe, para quem a dirige")
            .Produces<PainelEquipe>()
            .ComErros(401, 403, 404);

        api.MapGet("/empresa/painel", VerDaEmpresaAsync).WithTags("Painéis")
            .RequireAuthorization(Politicas.AdminDaEmpresa)
            .WithName("painelDaEmpresa")
            .WithSummary("Indicadores da empresa")
            .Produces<PainelEmpresa>()
            .ComErros(401, 403);
    }

    private static async Task<IResult> VerDaEquipeAsync(
        Guid equipeId, MontarPaineis montar, CancellationToken cancelamento) =>
        TypedResults.Ok(await montar.DaEquipeAsync(cancelamento));

    private static async Task<IResult> VerDaEmpresaAsync(
        MontarPaineis montar, CancellationToken cancelamento) =>
        TypedResults.Ok(await montar.DaEmpresaAsync(cancelamento));
}
