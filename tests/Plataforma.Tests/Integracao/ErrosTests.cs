using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao;

public sealed class ErrosTests(ApiDeTeste api) : IClassFixture<ApiDeTeste>
{
    private static readonly AuthenticationHeaderValue Credencial = new("Bearer", "teste");

    private readonly HttpClient _cliente = api.CreateClient();

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Validacao_traz_todos_os_campos_e_repete_a_primeira_mensagem()
    {
        var resposta = await _cliente.GetAsync("/api/teste/campos", Cancelamento);

        await resposta.ConferirProblemaAsync(HttpStatusCode.BadRequest, """
            {
              "status": 400,
              "title": "Dados inválidos",
              "detail": "Informe um CNPJ válido.",
              "errors": {
                "empresa.cnpj": ["Informe um CNPJ válido."],
                "admin.email": ["Informe um e-mail válido."]
              }
            }
            """);
    }

    [Theory]
    [InlineData("Validacao", 400, "Dados inválidos")]
    [InlineData("NaoAutenticado", 401, "Não autenticado")]
    [InlineData("SemPermissao", 403, "Sem permissão")]
    [InlineData("NaoEncontrado", 404, "Não encontrado")]
    [InlineData("Conflito", 409, "Conflito")]
    [InlineData("ArmazenamentoIndisponivel", 503, "Armazenamento indisponível")]
    [InlineData("AssistenteIndisponivel", 503, "Assistente indisponível")]
    [InlineData("TempoEsgotado", 504, "Tempo esgotado")]
    public async Task Falha_da_regra_vira_o_status_com_codigo(string tipo, int status, string titulo)
    {
        var resposta = await _cliente.GetAsync($"/api/teste/falha/{tipo}", Cancelamento);

        await resposta.ConferirProblemaAsync((HttpStatusCode)status, $$"""
            {
              "status": {{status}},
              "title": "{{titulo}}",
              "detail": "Mensagem da regra.",
              "codigo": "codigo_da_regra"
            }
            """);
    }

    [Theory]
    [InlineData("""{ "nome": """)]
    [InlineData("""{ "nome": {} }""")]
    public async Task Json_malformado_da_400_sem_campos(string corpo)
    {
        var resposta = await EnviarJsonAsync(_cliente, corpo);

        await resposta.ConferirProblemaAsync(HttpStatusCode.BadRequest, """
            { "status": 400, "title": "Dados inválidos", "detail": "Dados inválidos." }
            """);
    }

    [Fact]
    public async Task Json_malformado_responde_igual_em_desenvolvimento()
    {
        await using var desenvolvimento = new ApiDeTeste("Development");

        var resposta = await EnviarJsonAsync(desenvolvimento.CreateClient(), "{");

        await resposta.ConferirProblemaAsync(HttpStatusCode.BadRequest, """
            { "status": 400, "title": "Dados inválidos", "detail": "Dados inválidos." }
            """);
    }

    [Fact]
    public async Task Pedido_sem_corpo_vale_como_objeto_vazio()
    {
        var resposta = await _cliente.PostAsync("/api/teste/corpo", null, Cancelamento);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        await resposta.ConferirJsonAsync("""{ "nome": null }""");
    }

    [Theory]
    [InlineData("/api/teste/logado")]
    [InlineData("/api/teste/sem-politica")]
    public async Task Sem_credencial_da_401(string endereco)
    {
        var resposta = await _cliente.GetAsync(endereco, Cancelamento);

        await resposta.ConferirProblemaAsync(HttpStatusCode.Unauthorized, """
            {
              "status": 401,
              "title": "Não autenticado",
              "detail": "Entre de novo para continuar."
            }
            """);
    }

    [Fact]
    public async Task Politica_que_nega_da_403()
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Get, "/api/teste/negado");
        pedido.Headers.Authorization = Credencial;

        var resposta = await _cliente.SendAsync(pedido, Cancelamento);

        await resposta.ConferirProblemaAsync(HttpStatusCode.Forbidden, """
            {
              "status": 403,
              "title": "Sem permissão",
              "detail": "Seu papel não permite esta ação."
            }
            """);
    }

    [Theory]
    [InlineData("/api/nao-existe")]
    [InlineData("/api/teste/id/nao-e-guid")]
    public async Task Endereco_desconhecido_da_404(string endereco)
    {
        var resposta = await _cliente.GetAsync(endereco, Cancelamento);

        await resposta.ConferirProblemaAsync(HttpStatusCode.NotFound, """
            {
              "status": 404,
              "title": "Não encontrado",
              "detail": "Este endereço não existe."
            }
            """);
    }

    [Fact]
    public async Task Metodo_errado_da_405()
    {
        var resposta = await _cliente.DeleteAsync("/api/teste/valor", Cancelamento);

        await resposta.ConferirProblemaAsync(HttpStatusCode.MethodNotAllowed, """
            { "status": 405, "title": "Método não permitido" }
            """);
    }

    [Fact]
    public async Task Corpo_que_nao_e_json_da_415()
    {
        using var corpo = new StringContent("nome", Encoding.UTF8, "text/plain");

        var resposta = await _cliente.PostAsync("/api/teste/corpo", corpo, Cancelamento);

        await resposta.ConferirProblemaAsync(HttpStatusCode.UnsupportedMediaType, """
            { "status": 415, "title": "Formato não aceito" }
            """);
    }

    [Fact]
    public async Task Limite_de_pedidos_da_429_com_a_espera()
    {
        // Instância própria: o limite gasto aqui não pode afetar os outros testes.
        await using var propria = new ApiDeTeste();
        var cliente = propria.CreateClient();
        Assert.Equal(
            HttpStatusCode.OK,
            (await cliente.GetAsync("/api/teste/limitado", Cancelamento)).StatusCode);

        var resposta = await cliente.GetAsync("/api/teste/limitado", Cancelamento);

        await resposta.ConferirProblemaAsync(HttpStatusCode.TooManyRequests, """
            {
              "status": 429,
              "title": "Muitas tentativas",
              "detail": "Muitas tentativas. Aguarde um minuto e tente de novo."
            }
            """);
        Assert.InRange(resposta.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 60);
    }

    [Theory]
    [InlineData("Testes")]
    [InlineData("Development")]
    public async Task Excecao_da_500_sem_detalhe_interno(string ambiente)
    {
        await using var propria = new ApiDeTeste(ambiente);

        var resposta = await propria.CreateClient().GetAsync("/api/teste/excecao", Cancelamento);

        var texto = await resposta.Content.ReadAsStringAsync(Cancelamento);
        Assert.DoesNotContain("interno que", texto);
        Assert.DoesNotContain(nameof(InvalidOperationException), texto);
        var traceId = JsonNode.Parse(texto)!["traceId"]!.GetValue<string>();
        await resposta.ConferirProblemaAsync(HttpStatusCode.InternalServerError, $$"""
            {
              "status": 500,
              "title": "Erro interno",
              "detail": "Algo deu errado. Tente de novo em instantes.",
              "traceId": "{{traceId}}"
            }
            """);
        var linha = await propria.Log.EsperarAsync("GET /api/teste/excecao respondeu 500");
        Assert.EndsWith($"traceId={traceId}", linha);
    }

    [Fact]
    public async Task Arquivo_acima_do_limite_da_400_no_campo()
    {
        await using var propria = ComLimiteDeCorpo(1024);
        using var formulario = new MultipartFormDataContent
        {
            { new ByteArrayContent(new byte[4096]), "arquivo", "ata.pdf" },
        };

        var resposta = await propria.CreateClient()
            .PostAsync("/api/teste/arquivo", formulario, Cancelamento);

        await resposta.ConferirProblemaAsync(HttpStatusCode.BadRequest, """
            {
              "status": 400,
              "title": "Dados inválidos",
              "detail": "O arquivo passa do limite de 20 MB.",
              "errors": { "arquivo": ["O arquivo passa do limite de 20 MB."] }
            }
            """);
    }

    [Fact]
    public async Task Json_acima_do_limite_da_400_sem_campos()
    {
        await using var propria = ComLimiteDeCorpo(1024);

        var resposta = await EnviarJsonAsync(
            propria.CreateClient(), $$"""{ "nome": "{{new string('a', 4096)}}" }""");

        await resposta.ConferirProblemaAsync(HttpStatusCode.BadRequest, """
            { "status": 400, "title": "Dados inválidos", "detail": "Dados inválidos." }
            """);
    }

    [Fact]
    public void O_limite_do_corpo_comporta_um_arquivo_de_20_MB()
    {
        var limite = Opcoes<KestrelServerOptions>(api).Limits.MaxRequestBodySize;

        Assert.InRange(limite!.Value, 20 * 1024 * 1024 + 1, 25 * 1024 * 1024);
    }

    private static T Opcoes<T>(ApiDeTeste api) where T : class =>
        api.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<T>>().Value;

    /// <summary>Usa o Kestrel, porque o servidor em memória não aplica o limite do corpo.</summary>
    private static ApiDeTeste ComLimiteDeCorpo(long bytes)
    {
        var api = new ApiDeTeste();
        api.UseKestrel(o =>
        {
            o.Listen(IPAddress.Loopback, 0);
            o.Limits.MaxRequestBodySize = bytes;
        });
        return api;
    }

    private static Task<HttpResponseMessage> EnviarJsonAsync(HttpClient cliente, string json) =>
        cliente.PostAsync(
            "/api/teste/corpo",
            new StringContent(json, Encoding.UTF8, "application/json"),
            Cancelamento);
}
