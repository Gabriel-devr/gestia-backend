using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Plataforma.Application.Indexacao;
using Plataforma.Infrastructure;
using Plataforma.Infrastructure.Ia;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Indexacao;

/// <summary>O cliente do Gemini contra um servidor HTTP local que imita as respostas.</summary>
public sealed class GeminiTests : IAsyncLifetime
{
    private const string Chave = "chave-sigilosa";
    private const string Texto = "texto sigiloso do documento";

    /// <summary>Forma da recusa em <c>embedContent</c>.</summary>
    private const string ChaveInvalida = """
        { "error": { "code": 400, "message": "texto sigiloso", "status": "INVALID_ARGUMENT",
          "details": [{ "@type": "x", "reason": "API_KEY_INVALID" }, { "@type": "y" }] } }
        """;

    private static readonly PedidoAoLlm Pedido =
        new("Instrução", Texto, new JsonObject { ["type"] = "object" });

    private readonly ServidorHttpLocal _servidor = new();
    private readonly LogEmMemoria _log = new();
    private ServiceProvider? _servicos;

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _servidor.IniciarAsync();
        _servicos = Conectar(_servidor.Url);
    }

    /// <summary>Em nenhum teste a chave, o texto ou o corpo de uma resposta chega ao log.</summary>
    public async ValueTask DisposeAsync()
    {
        Assert.DoesNotContain(
            _log.Linhas, l => l.Contains("sigilos") || l.Contains(_servidor.Url));
        await _servicos!.DisposeAsync();
        await _servidor.DisposeAsync();
    }

    [Fact]
    public async Task Vetor_e_pedido_um_por_vez_com_o_titulo_e_volta_com_norma_1()
    {
        var valores = new float[768];
        (valores[0], valores[1]) = (3, 4);
        _servidor.Responder(
            200, JsonSerializer.Serialize(new { embedding = new { values = valores } }));

        var vetor = await PedirVetorAsync();

        Assert.Equal(768, vetor.Length);
        Assert.Equal((0.6f, 0.8f, 0f), (vetor[0], vetor[1], vetor[2]));
        var pedido = Assert.Single(_servidor.Pedidos);
        Assert.Equal("POST /v1beta/models/modelo-de-embedding:embedContent", pedido.Destino);
        Assert.Equal(Chave, pedido.Chave);
        ConferirJson(
            $$"""
            { "content": { "parts": [{ "text": "title: Norma | text: {{Texto}}" }] },
              "outputDimensionality": 768 }
            """,
            pedido.Corpo);
        Assert.Matches(@"^Gemini modelo-de-embedding respondeu 200 em \d+ ms\.$", Assert.Single(_log.Linhas));
    }

    [Fact]
    public async Task Pergunta_vai_marcada_como_pergunta()
    {
        var valores = new float[768];
        valores[0] = 1;
        _servidor.Responder(
            200, JsonSerializer.Serialize(new { embedding = new { values = valores } }));

        await _servicos!.GetRequiredService<IGeradorEmbedding>().DaPerguntaAsync(Texto, Cancelamento);

        ConferirJson(
            $$"""
            { "content": { "parts": [{ "text": "task: question answering | query: {{Texto}}" }] },
              "outputDimensionality": 768 }
            """,
            Assert.Single(_servidor.Pedidos).Corpo);
    }

    [Theory]
    [InlineData("""{ "embedding": { "values": [1, 2, 3] } }""")]
    [InlineData("""{ "embedding": { "values": "1" } }""")]
    [InlineData("""{ "embeddings": [] }""")]
    [InlineData("[]")]
    [InlineData("sigiloso, e não é json")]
    public async Task Vetor_fora_do_formato_e_recusado(string corpo)
    {
        _servidor.Responder(200, corpo);

        Assert.Equal(MotivoDaIa.RespostaInvalida, await FalharAsync(PedirVetorAsync));
    }

    [Fact]
    public async Task Vetor_nulo_ou_infinito_e_recusado()
    {
        foreach (var valor in new[] { "0", "1e300" })
        {
            _servidor.Responder(200, $$"""
                { "embedding": { "values": [{{string.Join(',', Enumerable.Repeat(valor, 768))}}] } }
                """);
            Assert.Equal(MotivoDaIa.RespostaInvalida, await FalharAsync(PedirVetorAsync));
        }
    }

    [Fact]
    public async Task Chat_nao_guarda_a_conversa_nem_usa_ferramenta_e_ignora_o_que_o_modelo_pensou()
    {
        _servidor.Responder(200, """
            { "status": "completed", "steps": [
              { "type": "thought", "content": [{ "type": "text", "text": "pensando" }] },
              { "type": "model_output", "content": [
                { "type": "text", "text": "{ \"a\":" }, { "type": "image" }, { "type": "text", "text": " 1 }" }] }] }
            """);

        Assert.Equal("""{ "a": 1 }""", await PedirTextoAsync());

        var pedido = Assert.Single(_servidor.Pedidos);
        Assert.Equal("POST /v1beta/interactions", pedido.Destino);
        Assert.Equal(Chave, pedido.Chave);
        ConferirJson(
            $$"""
            { "model": "modelo-de-chat", "store": false, "system_instruction": "Instrução",
              "input": "{{Texto}}",
              "response_format": { "type": "text", "mime_type": "application/json",
                "schema": { "type": "object" } },
              "generation_config": { "max_output_tokens": 4096 } }
            """,
            pedido.Corpo);
    }

    [Theory]
    [InlineData("""{ "status": "incomplete", "steps": [{ "type": "model_output", "content": [{ "type": "text", "text": "{" }] }] }""")]
    [InlineData("""{ "status": "completed", "steps": [{ "type": "thought" }] }""")]
    [InlineData("""{ "status": "completed" }""")]
    public async Task Chat_sem_resposta_inteira_e_recusado(string corpo)
    {
        _servidor.Responder(200, corpo);

        Assert.Equal(MotivoDaIa.RespostaInvalida, await FalharAsync(PedirTextoAsync));
    }

    [Theory]
    [InlineData(429, "", MotivoDaIa.Indisponivel)]
    [InlineData(500, "", MotivoDaIa.Indisponivel)]
    [InlineData(503, "<html>", MotivoDaIa.Indisponivel)]
    [InlineData(504, "", MotivoDaIa.Indisponivel)]
    [InlineData(408, "", MotivoDaIa.TempoEsgotado)]
    [InlineData(401, "", MotivoDaIa.Configuracao)]
    [InlineData(402, "", MotivoDaIa.Configuracao)]
    [InlineData(403, "", MotivoDaIa.Configuracao)]
    [InlineData(404, """{ "error": { "message": "sigiloso", "code": "not_found" } }""", MotivoDaIa.Configuracao)]
    [InlineData(400, ChaveInvalida, MotivoDaIa.Configuracao)]
    [InlineData(400, "[" + ChaveInvalida + "]", MotivoDaIa.Configuracao)]
    [InlineData(400, """{ "error": { "code": 400, "status": "FAILED_PRECONDITION" } }""", MotivoDaIa.Configuracao)]
    [InlineData(400, """{ "error": { "code": "failed_precondition" } }""", MotivoDaIa.Configuracao)]
    [InlineData(400, """{ "error": { "code": 400, "status": "INVALID_ARGUMENT" } }""", MotivoDaIa.PedidoRecusado)]
    [InlineData(400, """{ "error": { "code": "invalid_request", "message": "API_KEY_INVALID" } }""", MotivoDaIa.PedidoRecusado)]
    [InlineData(400, "[]", MotivoDaIa.PedidoRecusado)]
    [InlineData(400, "sigiloso", MotivoDaIa.PedidoRecusado)]
    [InlineData(413, "", MotivoDaIa.PedidoRecusado)]
    [InlineData(302, "", MotivoDaIa.PedidoRecusado)]
    public async Task Cada_recusa_tem_o_seu_motivo(int status, string corpo, MotivoDaIa motivo)
    {
        _servidor.Responder(status, corpo);

        Assert.Equal(motivo, await FalharAsync(PedirVetorAsync));
        Assert.Equal(motivo, await FalharAsync(PedirTextoAsync));
    }

    [Theory]
    [InlineData(null, "", null)]
    [InlineData("2", "", 2.0)]
    [InlineData(null, """{ "error": { "details": [{ "reason": "x" }, { "retryDelay": "37.5s" }] } }""", 37.5)]
    [InlineData(null, """[{ "error": { "details": [{ "retryDelay": "1s" }] } }]""", 1.0)]
    [InlineData("2", """{ "error": { "details": [{ "retryDelay": "37s" }] } }""", 2.0)]
    [InlineData(null, """{ "error": { "details": [{ "retryDelay": "logo" }] } }""", null)]
    [InlineData(null, """{ "error": { "details": [{ "retryDelay": "1e300s" }] } }""", null)]
    public async Task Recusa_leva_a_espera_que_o_servico_pediu(
        string? cabecalho, string corpo, double? segundos)
    {
        _servidor.AoPedir = contexto =>
        {
            contexto.Response.StatusCode = 429;
            contexto.Response.Headers.RetryAfter = cabecalho;
            return contexto.Response.WriteAsync(corpo, Cancelamento);
        };

        var erro = await Assert.ThrowsAsync<IaException>(PedirVetorAsync);

        Assert.Equal(segundos, erro.Espera?.TotalSeconds);
    }

    [Theory]
    [InlineData(503, true)]
    [InlineData(429, false)]
    [InlineData(500, false)]
    public async Task So_o_503_conta_como_sobrecarga(int status, bool sobrecarga)
    {
        _servidor.AoPedir = contexto =>
        {
            contexto.Response.StatusCode = status;
            contexto.Response.Headers.RetryAfter = "30";
            return Task.CompletedTask;
        };

        var erro = await Assert.ThrowsAsync<IaException>(PedirVetorAsync);

        Assert.Equal((MotivoDaIa.Indisponivel, sobrecarga), (erro.Motivo, erro.Sobrecarga));
    }

    [Fact]
    public async Task Servico_lento_fora_do_ar_ou_com_resposta_enorme()
    {
        _servidor.Responder(200, new string(' ', 2 * 1024 * 1024));
        Assert.Equal(MotivoDaIa.RespostaInvalida, await FalharAsync(PedirVetorAsync));

        _servidor.AoPedir = contexto =>
            Task.Delay(TimeSpan.FromSeconds(30), contexto.RequestAborted);
        await using var apressado = Conectar(_servidor.Url, "00:00:00.200");
        Assert.Equal(MotivoDaIa.TempoEsgotado, await FalharAsync(() => PedirVetorAsync(apressado)));

        await using var foraDoAr = Conectar("http://127.0.0.1:1");
        Assert.Equal(MotivoDaIa.Indisponivel, await FalharAsync(() => PedirVetorAsync(foraDoAr)));

        using var parada = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _servicos!
            .GetRequiredService<IGeradorEmbedding>().DoDocumentoAsync("Norma", Texto, parada.Token));
    }

    [Fact]
    public async Task Conferencia_diz_qual_modelo_falhou()
    {
        _servidor.AoPedir = contexto =>
        {
            contexto.Response.StatusCode = contexto.Request.Path.Value!.EndsWith("chat") ? 404 : 200;
            return contexto.Response.WriteAsync("{}", Cancelamento);
        };

        var falhas = await _servicos!.GetRequiredService<IModelosDeIa>().ConferirAsync(Cancelamento);

        Assert.Equal([new FalhaDeModelo("modelo-de-chat", MotivoDaIa.Configuracao, false)], falhas);
        Assert.Equal(
            ["GET /v1beta/models/modelo-de-embedding", "GET /v1beta/models/modelo-de-chat"],
            _servidor.Pedidos.Select(p => p.Destino));
    }

    private Task<float[]> PedirVetorAsync() => PedirVetorAsync(_servicos!);

    private static Task<float[]> PedirVetorAsync(ServiceProvider servicos) =>
        servicos.GetRequiredService<IGeradorEmbedding>().DoDocumentoAsync("Norma", Texto, Cancelamento);

    private Task<string> PedirTextoAsync() =>
        _servicos!.GetRequiredService<IClienteLlm>().GerarJsonAsync(Pedido, Cancelamento);

    private static async Task<MotivoDaIa> FalharAsync<T>(Func<Task<T>> pedir)
    {
        var erro = await Assert.ThrowsAsync<IaException>(pedir);
        Assert.Null(erro.InnerException);
        Assert.DoesNotContain("sigilos", erro.ToString());
        return erro.Motivo;
    }

    private static void ConferirJson(string esperado, string recebido) => Assert.True(
        JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(recebido)), recebido);

    private ServiceProvider Conectar(string url, string prazo = "00:00:10")
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(ApiDeTeste.ConfiguracaoMinima)
            {
                ["Gemini:Url"] = $"{url}/v1beta",
                ["Gemini:ApiKey"] = Chave,
                ["Gemini:PrazoDoEmbedding"] = prazo,
            })
            .Build();
        return new ServiceCollection()
            .AddInfrastructure(config)
            .AddLogging(l => l.SetMinimumLevel(LogLevel.Trace).AddProvider(_log))
            .BuildServiceProvider();
    }
}
