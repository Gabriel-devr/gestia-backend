using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Plataforma.Api.Erros;
using Plataforma.Application.Comum;
using Plataforma.Application.Equipes;
using PoliticasDaApi = Plataforma.Api.Seguranca.Politicas;

namespace Plataforma.Tests.Apoio;

/// <summary>Rotas que só existem nos testes, para exercitar o caminho comum a todos os pedidos.</summary>
public sealed class RotasDeTeste : IStartupFilter
{
    public const string Prefixo = "/api/teste";
    public const string LimiteDeUmPedido = "um-pedido";
    public const string DetalheInterno = "detalhe interno que ninguém pode ver";

    private static readonly string[] Politicas =
    [
        PoliticasDaApi.Logado, PoliticasDaApi.SuperAdmin, PoliticasDaApi.DaEmpresa,
        PoliticasDaApi.AdminDaEmpresa, PoliticasDaApi.DirecaoOuAdmin,
    ];

    private static readonly string[] PoliticasDeEquipe =
    [
        PoliticasDaApi.DiretorDaEquipe, PoliticasDaApi.MembroDaEquipe,
        PoliticasDaApi.GestaoDaEquipe, PoliticasDaApi.LeituraDaEquipe,
    ];

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        next(app);
        app.UseEndpoints(Mapear);
    };

    private static void Mapear(IEndpointRouteBuilder app)
    {
        var rotas = app.MapGroup(Prefixo).AllowAnonymous();

        rotas.MapGet("/valor", () => ((Result<Saida>)Exemplo).ParaResposta());
        rotas.MapGet("/vazio", () => Result.Ok.ParaResposta());
        rotas.MapGet("/criado", () => ((Result<Saida>)Exemplo).ParaResposta(
            s => TypedResults.Created((string?)null, s)));
        rotas.MapGet("/falha/{tipo}", (TipoFalha tipo) =>
            ((Result<Saida>)new Falha(tipo, "Mensagem da regra.", "codigo_da_regra")).ParaResposta());
        rotas.MapGet("/campos", () => ((Result)Falha.DeCampos(
            ("empresa.cnpj", "Informe um CNPJ válido."),
            ("admin.email", "Informe um e-mail válido."))).ParaResposta());
        rotas.MapGet("/excecao", void () => throw new InvalidOperationException(DetalheInterno));
        rotas.MapPost("/corpo", (Entrada? corpo) => corpo ?? new Entrada(null));
        rotas.MapPost("/arquivo", (IFormFile arquivo) => arquivo.Length).DisableAntiforgery();
        rotas.MapGet("/id/{id:guid}", (Guid id) => id);
        rotas.MapGet("/limitado", () => "ok").RequireRateLimiting(LimiteDeUmPedido);
        rotas.MapGet("/ip", (HttpContext contexto) =>
            contexto.Connection.RemoteIpAddress?.ToString() ?? "");

        var protegidas = app.MapGroup(Prefixo);
        protegidas.MapGet("/sem-politica", () => "ok");
        protegidas.MapGet("/logado", () => "ok").RequireAuthorization();
        protegidas.MapGet("/negado", () => "ok").RequireAuthorization(p => p.RequireRole("Outro"));
        foreach (var politica in Politicas)
        {
            protegidas.MapGet($"/politica/{politica}", () => "ok").RequireAuthorization(politica);
        }

        foreach (var politica in PoliticasDeEquipe)
        {
            protegidas.MapGet(
                    $"/equipes/{{equipeId:guid}}/{politica}",
                    (Guid equipeId, EquipeAtual equipe) =>
                        new { equipe.Equipe.Id, Papel = equipe.Papel.ToString() })
                .RequireAuthorization(politica);
        }

        protegidas.MapGet("/quem", (IUsuarioAtual usuario, IContextoOrganizacao contexto) => new
        {
            usuario.Id,
            Papel = usuario.Papel.ToString(),
            usuario.OrganizacaoId,
            Contexto = contexto.OrganizacaoId,
        });
    }

    private static Saida Exemplo => new(
        "Ata",
        null,
        new DateOnly(2026, 12, 3),
        new DateTimeOffset(2026, 12, 23, 10, 0, 0, 7, TimeSpan.FromHours(-3)),
        null,
        HttpStatusCode.Accepted);

    public sealed record Entrada(string? Nome);

    public sealed record Saida(
        string NomeCompleto,
        string? Descricao,
        DateOnly Prazo,
        DateTimeOffset CriadoEm,
        DateTimeOffset? ConcluidaEm,
        HttpStatusCode Status);
}
