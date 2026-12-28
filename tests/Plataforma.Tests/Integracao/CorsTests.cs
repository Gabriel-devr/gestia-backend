using System.Net;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao;

public sealed class CorsTests
{
    private const string CabecalhoDaOrigem = "Access-Control-Allow-Origin";

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("campos", HttpStatusCode.BadRequest)]
    [InlineData("logado", HttpStatusCode.Unauthorized)]
    [InlineData("nao-existe", HttpStatusCode.NotFound)]
    [InlineData("excecao", HttpStatusCode.InternalServerError)]
    public async Task Navegador_consegue_ler_os_erros(string rota, HttpStatusCode status)
    {
        await using var api = new ApiDeTeste();

        var resposta = await PedirAsync(api, HttpMethod.Get, rota);

        Assert.Equal(status, resposta.StatusCode);
        Assert.Equal(
            ApiDeTeste.OrigemPermitida, Assert.Single(resposta.Headers.GetValues(CabecalhoDaOrigem)));
    }

    [Fact]
    public async Task Navegador_consegue_ler_o_429()
    {
        await using var api = new ApiDeTeste();
        await PedirAsync(api, HttpMethod.Get, "limitado");

        var resposta = await PedirAsync(api, HttpMethod.Get, "limitado");

        Assert.Equal(HttpStatusCode.TooManyRequests, resposta.StatusCode);
        Assert.True(resposta.Headers.Contains(CabecalhoDaOrigem));
    }

    [Fact]
    public async Task Preflight_libera_metodos_e_cabecalhos_sem_credenciais()
    {
        await using var api = new ApiDeTeste();

        var resposta = await PedirAsync(api, HttpMethod.Options, "logado");

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        Assert.Equal(
            "GET,POST,PUT,PATCH,DELETE",
            Assert.Single(resposta.Headers.GetValues("Access-Control-Allow-Methods")));
        Assert.Equal(
            "Authorization,Content-Type",
            Assert.Single(resposta.Headers.GetValues("Access-Control-Allow-Headers")));
        Assert.False(resposta.Headers.Contains("Access-Control-Allow-Credentials"));
    }

    [Fact]
    public async Task Outra_origem_nao_e_liberada()
    {
        await using var api = new ApiDeTeste();

        var resposta = await PedirAsync(api, HttpMethod.Get, "valor", "https://outro.exemplo");

        Assert.False(resposta.Headers.Contains(CabecalhoDaOrigem));
    }

    [Fact]
    public async Task Aceita_varias_origens_separadas_por_virgula()
    {
        await using var api = new ApiDeTeste(
            "Testes", ("Cors:Origens", "https://um.exemplo, https://dois.exemplo"));

        var resposta = await PedirAsync(api, HttpMethod.Get, "valor", "https://dois.exemplo");

        Assert.True(resposta.Headers.Contains(CabecalhoDaOrigem));
    }

    private static async Task<HttpResponseMessage> PedirAsync(
        ApiDeTeste api, HttpMethod metodo, string rota, string origem = ApiDeTeste.OrigemPermitida)
    {
        using var pedido = new HttpRequestMessage(metodo, $"/api/teste/{rota}");
        pedido.Headers.Add("Origin", origem);
        if (metodo == HttpMethod.Options)
        {
            pedido.Headers.Add("Access-Control-Request-Method", "PATCH");
            pedido.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        }

        return await api.CreateClient().SendAsync(pedido, Cancelamento);
    }
}
