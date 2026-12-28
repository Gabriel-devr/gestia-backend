using System.Net;
using System.Net.Http.Json;
using System.Text;
using Plataforma.Api.Pipeline;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Acesso;

/// <summary>Cada teste sobe a própria API, com os limites de verdade.</summary>
public sealed class LimitesTests
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/api/auth/login", 10)]
    [InlineData("/api/empresas/cadastro", 5)]
    [InlineData("/api/auth/esqueci-senha", 5)]
    [InlineData("/api/auth/redefinir-senha", 5)]
    [InlineData("/api/auth/renovar", 30)]
    public async Task Cada_rota_publica_tem_o_seu_limite_por_ip(string endereco, int limite)
    {
        await using var api = ComLimitesDeVerdade();
        var cliente = api.CreateClient();

        for (var i = 0; i < limite; i++)
        {
            Assert.NotEqual(
                HttpStatusCode.TooManyRequests, (await PostarAsync(cliente, endereco)).StatusCode);
        }

        var recusa = await PostarAsync(cliente, endereco);
        await recusa.ConferirProblemaAsync(HttpStatusCode.TooManyRequests, """
            {
              "status": 429,
              "title": "Muitas tentativas",
              "detail": "Muitas tentativas. Aguarde um minuto e tente de novo."
            }
            """);
        Assert.InRange(recusa.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 60);
        Assert.NotEqual(
            HttpStatusCode.TooManyRequests,
            (await PostarAsync(cliente, endereco, ip: "198.51.100.2")).StatusCode);
    }

    [Fact]
    public async Task O_login_tambem_tem_limite_por_conta_venha_de_onde_vier()
    {
        await using var api = ComLimitesDeVerdade(("Limites:LoginPorEmail", "3"));
        var cliente = api.CreateClient();
        // Sem senha: o limite conta antes da validação, e o teste não precisa de banco.
        for (var i = 1; i <= 3; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, await EntrarAsync("Ana@exemplo.com", i));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, await EntrarAsync(" ana@EXEMPLO.com ", 4));
        Assert.Equal(HttpStatusCode.BadRequest, await EntrarAsync("bia@exemplo.com", 5));

        async Task<HttpStatusCode> EntrarAsync(string email, int ip) => (await PostarAsync(
            cliente, "/api/auth/login", new { email }, $"198.51.100.{ip}")).StatusCode;
    }

    [Theory]
    [InlineData("/api/auth/login")]
    [InlineData("/api/empresas/cadastro")]
    [InlineData("/api/auth/esqueci-senha")]
    [InlineData("/api/auth/redefinir-senha")]
    public async Task Rota_publica_recusa_corpo_grande(string endereco)
    {
        // O servidor em memória não aplica o limite do corpo.
        await using var api = new ApiDeTeste();
        api.UseKestrel(o => o.Listen(IPAddress.Loopback, 0));
        var corpo = $$"""{ "email": "{{new string('a', 16 * 1024)}}" }""";

        var resposta = await api.CreateClient().PostAsync(
            endereco, new StringContent(corpo, Encoding.UTF8, "application/json"), Cancelamento);

        await resposta.ConferirProblemaAsync(HttpStatusCode.BadRequest, """
            { "status": 400, "title": "Dados inválidos", "detail": "Dados inválidos." }
            """);
    }

    // Em produção o IP vem de um cabeçalho, e o teste consegue escolhê-lo.
    private static ApiDeTeste ComLimitesDeVerdade(
        params (string Chave, string? Valor)[] configuracao) =>
        new(
            "Production",
            [
                ("Proxy:Segredo", "segredo-falso-dos-testes"),
                ("Limites:Login", null),
                ("Limites:LoginPorEmail", null),
                ("Limites:Cadastro", null),
                ("Limites:EsqueciSenha", null),
                ("Limites:RedefinirSenha", null),
                ("Limites:Renovar", null),
                .. configuracao,
            ]);

    private static async Task<HttpResponseMessage> PostarAsync(
        HttpClient cliente, string endereco, object? corpo = null, string ip = "198.51.100.1")
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, endereco);
        pedido.Headers.Add(IpDoCliente.CabecalhoDaBorda, ip);
        pedido.Content = corpo is null ? null : JsonContent.Create(corpo);
        return await cliente.SendAsync(pedido, Cancelamento);
    }
}
