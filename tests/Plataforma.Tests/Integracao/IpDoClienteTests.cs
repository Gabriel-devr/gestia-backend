using Plataforma.Api.Pipeline;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao;

public sealed class IpDoClienteTests
{
    private const string Segredo = "segredo-falso-dos-testes";
    private const string DoSite = "203.0.113.10";
    private const string DaBorda = "198.51.100.20";

    [Theory]
    [InlineData(Segredo, DoSite, DaBorda, DoSite)]
    [InlineData("errado", DoSite, DaBorda, DaBorda)]
    [InlineData(null, DoSite, DaBorda, DaBorda)]
    [InlineData(null, null, "2001:db8:1:2:3:4:5:6", "2001:db8:1:2::")]
    [InlineData(null, null, "::ffff:198.51.100.20", DaBorda)]
    // Sem um IP só no cabeçalho, vale o da conexão, que no servidor em memória não existe.
    [InlineData(null, null, "198.51.100.20, 203.0.113.10", null)]
    [InlineData(null, null, "invalido", null)]
    [InlineData(Segredo, null, DaBorda, null)]
    public async Task Em_producao_o_ip_vem_do_cabecalho_confiavel(
        string? segredo, string? doSite, string? daBorda, string? esperado)
    {
        await using var api = new ApiDeTeste("Production", ("Proxy:Segredo", Segredo));

        Assert.Equal(esperado, await LerIpAsync(api, segredo, doSite, daBorda));
    }

    [Fact]
    public async Task Fora_de_producao_os_cabecalhos_sao_ignorados()
    {
        await using var api = new ApiDeTeste();

        Assert.Null(await LerIpAsync(api, null, DoSite, DaBorda));
    }

    private static async Task<string?> LerIpAsync(
        ApiDeTeste api, string? segredo, string? doSite, string? daBorda)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Get, "/api/teste/ip");
        pedido.Headers.TryAddWithoutValidation(IpDoCliente.CabecalhoDoSegredo, segredo);
        pedido.Headers.TryAddWithoutValidation(IpDoCliente.CabecalhoDoSite, doSite);
        pedido.Headers.TryAddWithoutValidation(IpDoCliente.CabecalhoDaBorda, daBorda);

        var resposta = await api.CreateClient()
            .SendAsync(pedido, TestContext.Current.CancellationToken);
        resposta.EnsureSuccessStatusCode();
        var ip = await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return ip.Length == 0 ? null : ip;
    }
}
