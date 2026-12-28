using System.Net;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao;

public sealed class RespostasTests(ApiDeTeste api) : IClassFixture<ApiDeTeste>
{
    // "status" prova o enum como texto; "criadoEm", a conversão para UTC com três casas.
    private const string Exemplo = """
        {
          "nomeCompleto": "Ata",
          "descricao": null,
          "prazo": "2026-12-03",
          "criadoEm": "2026-12-23T13:00:00.007Z",
          "concluidaEm": null,
          "status": "Accepted"
        }
        """;

    private readonly HttpClient _cliente = api.CreateClient();

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/api/teste/valor", HttpStatusCode.OK)]
    [InlineData("/api/teste/criado", HttpStatusCode.Created)]
    public async Task Json_sai_no_formato_do_contrato(string endereco, HttpStatusCode status)
    {
        var resposta = await _cliente.GetAsync(endereco, Cancelamento);

        Assert.Equal(status, resposta.StatusCode);
        await resposta.ConferirJsonAsync(Exemplo);
    }

    [Fact]
    public async Task Resultado_sem_valor_da_204()
    {
        var resposta = await _cliente.GetAsync("/api/teste/vazio", Cancelamento);

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
    }

    [Theory]
    [InlineData("/api/teste/valor")]
    [InlineData("/api/teste/logado")]
    [InlineData("/api/teste/excecao")]
    [InlineData("/api/nao-existe")]
    public async Task Resposta_da_api_nunca_fica_em_cache(string endereco)
    {
        var resposta = await _cliente.GetAsync(endereco, Cancelamento);

        Assert.Equal("no-store", resposta.Headers.CacheControl?.ToString());
        Assert.Equal("nosniff", Assert.Single(resposta.Headers.GetValues("X-Content-Type-Options")));
    }

    [Fact]
    public async Task Health_e_publico()
    {
        var resposta = await _cliente.GetAsync("/health", Cancelamento);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Theory]
    [InlineData("Development", HttpStatusCode.OK)]
    [InlineData("Testes", HttpStatusCode.NotFound)]
    public async Task Documentacao_so_existe_em_desenvolvimento(string ambiente, HttpStatusCode status)
    {
        await using var propria = new ApiDeTeste(ambiente);
        var cliente = propria.CreateClient();

        foreach (var endereco in new[] { "/openapi/v1.json", "/swagger/index.html" })
        {
            var resposta = await cliente.GetAsync(endereco, Cancelamento);
            Assert.Equal(status, resposta.StatusCode);
        }
    }

    [Fact]
    public async Task Log_traz_a_rota_e_quem_pediu_sem_a_query_string()
    {
        using var pedido = new HttpRequestMessage(
            HttpMethod.Get, "/api/teste/logado?busca=texto-da-pessoa");
        pedido.Headers.Add("Authorization", "Bearer teste");

        await _cliente.SendAsync(pedido, Cancelamento);

        var linha = await api.Log.EsperarAsync("GET /api/teste/logado respondeu 200");
        Assert.Contains(AutenticacaoDeTeste.UsuarioId, linha);
        Assert.Contains(AutenticacaoDeTeste.EmpresaId, linha);
        // Vale para todas as categorias: o ASP.NET Core também registra o endereço se o nível baixar.
        Assert.DoesNotContain(
            api.Log.Linhas, l => l.Contains("texto-da-pessoa", StringComparison.Ordinal));
    }
}
