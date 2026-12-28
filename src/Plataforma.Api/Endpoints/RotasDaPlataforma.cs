using System.ComponentModel;
using Plataforma.Api.Documentacao;
using Plataforma.Api.Erros;
using Plataforma.Api.Seguranca;
using Plataforma.Application.Empresas;
using Plataforma.Domain.Organizacoes;

namespace Plataforma.Api.Endpoints;

/// <summary>As empresas, para o dono da plataforma. Só cadastro e contadores.</summary>
internal static class RotasDaPlataforma
{
    public static void MapPlataforma(this IEndpointRouteBuilder api)
    {
        var empresas = api.MapGroup("/plataforma/empresas").WithTags("Plataforma")
            .RequireAuthorization(Politicas.SuperAdmin);

        empresas.MapGet("", ListarAsync)
            .WithName("listarEmpresas")
            .WithSummary("Empresas cadastradas, por nome")
            .ComFiltro<StatusOrganizacao>("status")
            .Produces<IReadOnlyList<EmpresaDaPlataforma>>()
            .ComErros(401, 403);

        empresas.MapPatch("/{id:guid}/status", AlterarStatusAsync)
            .WithName("alterarStatusEmpresa")
            .WithSummary("Ativa ou suspende a empresa")
            .WithDescription(
                "Suspender derruba na hora quem está dentro. Reativar devolve as sessões ainda no prazo.")
            .Produces<EmpresaDaPlataforma>()
            .ComErros(400, 401, 403, 404);
    }

    private static async Task<IResult> ListarAsync(
        string? status,
        [Description("Trecho do nome ou do CNPJ, com ou sem pontuação")]
        string? busca,
        ConsultarEmpresas consultar,
        CancellationToken cancelamento) =>
        TypedResults.Ok(await consultar.ListarAsync(status, busca, cancelamento));

    private static async Task<IResult> AlterarStatusAsync(
        Guid id,
        MudarStatusDaEmpresa? corpo,
        AlterarStatusDaEmpresa alterar,
        CancellationToken cancelamento) =>
        (await alterar.ExecutarAsync(id, corpo ?? new(null), cancelamento)).ParaResposta();
}
