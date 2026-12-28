using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao;

/// <summary>
/// O que a API expõe. Rota nova entra nas duas tabelas de propósito: assim, ninguém a publica sem dizer
/// quem pode usá-la.
/// </summary>
public sealed class RotasTests
{
    private const string Publica = "pública";

    private static readonly string[] Esperadas =
    [
        $"GET /api/me: Logado",
        $"POST /api/auth/esqueci-senha: {Publica}",
        $"POST /api/auth/login: {Publica}",
        $"POST /api/auth/redefinir-senha: {Publica}",
        $"POST /api/auth/renovar: {Publica}",
        $"POST /api/auth/sair: {Publica}",
        $"POST /api/empresas/cadastro: {Publica}",
    ];

    [Theory]
    [InlineData("Testes")]
    [InlineData("Development", "GET /openapi/{documentName}.json: " + Publica)]
    public async Task Toda_rota_declara_quem_pode_usa_la(string ambiente, params string[] outras)
    {
        await using var api = new ApiDeTeste(ambiente);
        // Um pedido garante que as rotas já foram montadas.
        await api.CreateClient().GetAsync("/health", TestContext.Current.CancellationToken);

        var rotas = api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Cast<RouteEndpoint>()
            .Where(e => !e.RoutePattern.RawText!.StartsWith(
                RotasDeTeste.Prefixo, StringComparison.Ordinal))
            .SelectMany(Descrever)
            .Distinct();

        Assert.Equal(
            Esperadas.Append($"* /health: {Publica}").Concat(outras).Order(StringComparer.Ordinal),
            rotas.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Documento_descreve_as_respostas_e_a_autenticacao_de_cada_rota()
    {
        var documento = await LerDocumentoAsync();

        var rotas = documento.GetProperty("paths").EnumerateObject()
            .Where(p => !p.Name.StartsWith(RotasDeTeste.Prefixo, StringComparison.Ordinal))
            .SelectMany(p => p.Value.EnumerateObject().Select(o =>
                $"{o.Name} {p.Name} {string.Join(',', o.Value.GetProperty("responses")
                    .EnumerateObject().Select(r => r.Name))}"
                    + (o.Value.TryGetProperty("security", out _) ? " com token" : "")));

        Assert.Equal(
            [
                "get /api/me 200,401 com token",
                "post /api/auth/esqueci-senha 204,400,429",
                "post /api/auth/login 200,400,401,403,429",
                "post /api/auth/redefinir-senha 204,400,429",
                "post /api/auth/renovar 200,401,429",
                "post /api/auth/sair 204",
                "post /api/empresas/cadastro 201,400,409,429",
            ],
            rotas.Order(StringComparer.Ordinal));
        Assert.Equal(
            """{"type":"http","scheme":"bearer","bearerFormat":"JWT"}""",
            JsonSerializer.Serialize(
                documento.GetProperty("components").GetProperty("securitySchemes")
                    .GetProperty("bearer")));
    }

    [Fact]
    public async Task Documento_descreve_os_campos_como_o_site_os_conhece()
    {
        var documento = await LerDocumentoAsync();
        var esquemas = documento.GetProperty("components").GetProperty("schemas");

        Assert.Equal(
            "Credenciais",
            Tipo(documento.GetProperty("paths").GetProperty("/api/auth/login").GetProperty("post")
                .GetProperty("requestBody").GetProperty("content").GetProperty("application/json")
                .GetProperty("schema")));
        Assert.Equal(["email:string", "senha:string"], Campos("Credenciais"));
        Assert.Equal(["admin:NovoAdmin", "empresa:NovaEmpresa"], Campos("CadastrarEmpresa"));
        Assert.Equal(["token:string", "usuario:Usuario"], Campos("RespostaLogin"));
        Assert.Equal(
            [
                "email:string", "id:string", "nome:string", "organizacaoId:null|string",
                "papelSistema:PapelSistema",
            ],
            Campos("Usuario"));
        Assert.Equal(
            ["equipeId:string", "nome:string", "papel:PapelEquipe", "totalMembros:integer"],
            Campos("MinhaEquipe"));
        Assert.Equal(
            [
                "codigo:string", "detail:string", "errors:object", "status:integer", "title:string",
                "traceId:string",
            ],
            Campos("ProblemDetails"));
        Assert.Equal("string", Tipo(esquemas.GetProperty("PapelSistema")));
        Assert.Equal(["status", "title"], Obrigatorios("ProblemDetails"));
        Assert.Equal(["email", "senha"], Obrigatorios("Credenciais"));

        IEnumerable<string> Campos(string nome) => esquemas.GetProperty(nome)
            .GetProperty("properties").EnumerateObject()
            .Select(p => $"{p.Name}:{Tipo(p.Value)}").Order(StringComparer.Ordinal);

        IEnumerable<string?> Obrigatorios(string nome) => esquemas.GetProperty(nome)
            .GetProperty("required").EnumerateArray().Select(r => r.GetString()).Order();
    }

    private static string Tipo(JsonElement campo)
    {
        if (campo.TryGetProperty("$ref", out var referencia))
        {
            return referencia.GetString()!.Split('/')[^1];
        }

        if (!campo.TryGetProperty("type", out var tipo))
        {
            return $"sem tipo {campo}";
        }

        return tipo.ValueKind == JsonValueKind.Array
            ? string.Join('|', tipo.EnumerateArray().Select(t => t.GetString()).Order())
            : tipo.GetString()!;
    }

    private static async Task<JsonElement> LerDocumentoAsync()
    {
        await using var api = new ApiDeTeste("Development");
        var texto = await api.CreateClient().GetStringAsync(
            "/openapi/v1.json", TestContext.Current.CancellationToken);
        return JsonDocument.Parse(texto).RootElement;
    }

    private static IEnumerable<string> Descrever(RouteEndpoint rota)
    {
        var metodos = rota.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["*"];
        var politicas = rota.Metadata.GetOrderedMetadata<IAuthorizeData>()
            .Select(a => a.Policy ?? "sem nome");
        var acesso = rota.Metadata.GetMetadata<IAllowAnonymous>() is not null
            ? Publica
            : string.Join(" e ", politicas.DefaultIfEmpty("SEM POLÍTICA"));
        return metodos.Select(m => $"{m} {rota.RoutePattern.RawText}: {acesso}");
    }
}
