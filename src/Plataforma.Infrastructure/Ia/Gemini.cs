using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Plataforma.Application.Indexacao;
using Plataforma.Domain.Documentos;

namespace Plataforma.Infrastructure.Ia;

/// <summary>Fala com a API do Gemini.</summary>
/// <remarks>
/// O pedido leva texto de documentos, e a resposta também pode trazê-lo. Nenhum dos dois vai para o log nem
/// para uma exceção, assim como a chave.
/// </remarks>
internal sealed partial class Gemini(
    HttpClient http, IOptions<OpcoesGemini> opcoes, ILogger<Gemini> log)
    : IGeradorEmbedding, IClienteLlm, IModelosDeIa
{
    /// <summary>Inclui o que o modelo gasta pensando antes de responder.</summary>
    private const int TokensDaResposta = 4_096;

    private static readonly string[] MotivosDeConfiguracao =
    [
        "API_KEY_INVALID", "API_KEY_EXPIRED", "FAILED_PRECONDITION", "failed_precondition",
        "authentication", "permission_denied",
    ];

    private readonly string _raiz = opcoes.Value.Url.TrimEnd('/');

    public static void Configurar(IServiceProvider servicos, HttpClient http)
    {
        var opcoes = servicos.GetRequiredService<IOptions<OpcoesGemini>>().Value;
        http.DefaultRequestHeaders.Add("x-goog-api-key", opcoes.ApiKey);
        // Cada pedido tem o próprio prazo.
        http.Timeout = Timeout.InfiniteTimeSpan;
        http.MaxResponseContentBufferSize = 1024 * 1024;
    }

    /// <summary>
    /// Um texto por pedido: várias partes no mesmo pedido viram um vetor só. O tipo de tarefa vai no
    /// começo do texto, porque este modelo não aceita o campo próprio para isso.
    /// </summary>
    public Task<float[]> DoDocumentoAsync(
        string titulo, string texto, CancellationToken cancelamento) =>
        GerarVetorAsync($"title: {titulo} | text: {texto}", cancelamento);

    public Task<float[]> DaPerguntaAsync(string pergunta, CancellationToken cancelamento) =>
        GerarVetorAsync($"task: question answering | query: {pergunta}", cancelamento);

    public async Task<string> GerarJsonAsync(PedidoAoLlm pedido, CancellationToken cancelamento)
    {
        var modelo = opcoes.Value.ModeloChat;
        using var resposta = await PedirAsync(
            HttpMethod.Post,
            "/interactions",
            modelo,
            new
            {
                model = modelo,
                // O padrão do serviço é guardar a conversa.
                store = false,
                system_instruction = pedido.Instrucao,
                input = pedido.Entrada,
                response_format = new
                {
                    type = "text",
                    mime_type = "application/json",
                    schema = pedido.Esquema,
                },
                generation_config = new { max_output_tokens = TokensDaResposta },
            },
            opcoes.Value.PrazoDoChat,
            cancelamento);
        return LerTexto(resposta.RootElement) ?? throw ForaDoCombinado(modelo);
    }

    private async Task<float[]> GerarVetorAsync(string texto, CancellationToken cancelamento)
    {
        var modelo = opcoes.Value.ModeloEmbedding;
        using var resposta = await PedirAsync(
            HttpMethod.Post,
            $"/models/{modelo}:embedContent",
            modelo,
            new
            {
                content = new { parts = new[] { new { text = texto } } },
                outputDimensionality = BlocoBusca.Dimensoes,
            },
            opcoes.Value.PrazoDoEmbedding,
            cancelamento);
        return LerVetor(resposta.RootElement) ?? throw ForaDoCombinado(modelo);
    }

    public async Task<IReadOnlyList<FalhaDeModelo>> ConferirAsync(
        CancellationToken cancelamento)
    {
        var falhas = new List<FalhaDeModelo>();
        foreach (var (modelo, paraIndexar) in new[]
            { (opcoes.Value.ModeloEmbedding, true), (opcoes.Value.ModeloChat, false) })
        {
            try
            {
                (await PedirAsync(
                    HttpMethod.Get, $"/models/{modelo}", modelo, corpo: null,
                    opcoes.Value.PrazoDoEmbedding, cancelamento)).Dispose();
            }
            catch (IaException erro)
            {
                falhas.Add(new(modelo, erro.Motivo, paraIndexar));
            }
        }

        return falhas;
    }

    private async Task<JsonDocument> PedirAsync(
        HttpMethod metodo,
        string endereco,
        string modelo,
        object? corpo,
        TimeSpan prazo,
        CancellationToken cancelamento)
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancelamento);
        limite.CancelAfter(prazo);
        using var pedido = new HttpRequestMessage(metodo, _raiz + endereco)
        {
            Content = corpo is null ? null : JsonContent.Create(corpo),
        };
        var inicio = Stopwatch.GetTimestamp();
        try
        {
            using var resposta = await http.SendAsync(pedido, limite.Token);
            var texto = await resposta.Content.ReadAsStringAsync(limite.Token);
            Respondeu(modelo, (int)resposta.StatusCode, Duracao());
            return resposta.StatusCode == HttpStatusCode.OK
                ? JsonDocument.Parse(texto)
                : throw Recusar(resposta, texto);
        }
        catch (JsonException)
        {
            throw ForaDoCombinado(modelo);
        }
        catch (OperationCanceledException) when (!cancelamento.IsCancellationRequested)
        {
            SemResposta(modelo, "passou do prazo", Duracao());
            throw new IaException(MotivoDaIa.TempoEsgotado);
        }
        catch (HttpRequestException erro)
            when (erro.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded)
        {
            throw ForaDoCombinado(modelo);
        }
        catch (Exception erro) when (erro is HttpRequestException or IOException
            && !cancelamento.IsCancellationRequested)
        {
            SemResposta(
                modelo, (erro as HttpRequestException)?.HttpRequestError.ToString() ?? "conexão",
                Duracao());
            throw new IaException(MotivoDaIa.Indisponivel);
        }

        long Duracao() => (long)Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
    }

    private static IaException Recusar(HttpResponseMessage resposta, string corpo)
    {
        var erro = LerErro(corpo);
        return new IaException(
            Classificar(resposta.StatusCode, erro),
            resposta.Headers.RetryAfter?.Delta ?? EsperaPedida(erro),
            sobrecarga: resposta.StatusCode == HttpStatusCode.ServiceUnavailable);
    }

    /// <summary>O 400 serve a chave inválida e a pedido malformado. Quem os separa é o corpo.</summary>
    private static MotivoDaIa Classificar(HttpStatusCode status, JsonElement erro) => (int)status switch
    {
        408 => MotivoDaIa.TempoEsgotado,
        429 or >= 500 => MotivoDaIa.Indisponivel,
        401 or 402 or 403 or 404 => MotivoDaIa.Configuracao,
        400 when Motivos(erro).Any(MotivosDeConfiguracao.Contains) => MotivoDaIa.Configuracao,
        _ => MotivoDaIa.PedidoRecusado,
    };

    /// <summary>
    /// O erro descrito no corpo, ou nada. Conforme a rota, ele vem em um objeto ou em uma lista com um
    /// objeto.
    /// </summary>
    private static JsonElement LerErro(string corpo)
    {
        try
        {
            using var json = JsonDocument.Parse(corpo);
            var raiz = json.RootElement;
            if (raiz.ValueKind == JsonValueKind.Array && raiz.GetArrayLength() > 0)
            {
                raiz = raiz[0];
            }

            return Campo(raiz, "error")?.Clone() ?? default;
        }
        catch (JsonException)
        {
            // Página de erro de um proxy, por exemplo. O status basta.
            return default;
        }
    }

    /// <summary>O que o erro diz em <c>code</c>, <c>status</c> e <c>details[].reason</c>.</summary>
    private static IEnumerable<string> Motivos(JsonElement erro) =>
        Itens(erro, "details").Select(d => Texto(d, "reason"))
            .Append(Texto(erro, "code"))
            .Append(Texto(erro, "status"))
            .OfType<string>();

    /// <summary>A espera que a recusa por cota traz em <c>details[].retryDelay</c>, como "37s".</summary>
    private static TimeSpan? EsperaPedida(JsonElement erro) =>
        Itens(erro, "details").Select(d => Texto(d, "retryDelay")).OfType<string>()
            .Select(LerSegundos).FirstOrDefault();

    private static TimeSpan? LerSegundos(string duracao) =>
        duracao.EndsWith('s')
        && double.TryParse(
            duracao.AsSpan(..^1), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture,
            out var segundos)
        && segundos < TimeSpan.SecondsPerDay
            ? TimeSpan.FromSeconds(segundos)
            : null;

    /// <summary>Com norma 1. Nulo se não é um vetor do tamanho pedido.</summary>
    private static float[]? LerVetor(JsonElement raiz)
    {
        if (Campo(raiz, "embedding") is not { } embedding)
        {
            return null;
        }

        var vetor = Itens(embedding, "values")
            .Select(v => v.ValueKind == JsonValueKind.Number && v.TryGetSingle(out var n) ? n : float.NaN)
            .ToArray();
        var norma = Math.Sqrt(vetor.Sum(n => (double)n * n));
        return vetor.Length == BlocoBusca.Dimensoes && double.IsFinite(norma) && norma > 0
            ? [.. vetor.Select(n => (float)(n / norma))]
            : null;
    }

    /// <summary>Junta o que o modelo respondeu. O que ele pensou antes vem em outro passo e fica de fora.</summary>
    private static string? LerTexto(JsonElement raiz)
    {
        if (Texto(raiz, "status") != "completed")
        {
            return null;
        }

        var partes = Itens(raiz, "steps")
            .Where(p => Texto(p, "type") == "model_output")
            .SelectMany(p => Itens(p, "content"))
            .Where(c => Texto(c, "type") == "text")
            .Select(c => Texto(c, "text"));
        return string.Concat(partes) is { Length: > 0 } texto ? texto : null;
    }

    private static JsonElement? Campo(JsonElement objeto, string nome) =>
        objeto.ValueKind == JsonValueKind.Object && objeto.TryGetProperty(nome, out var valor)
            ? valor
            : null;

    private static string? Texto(JsonElement objeto, string nome) =>
        Campo(objeto, nome) is { ValueKind: JsonValueKind.String } texto ? texto.GetString() : null;

    private static IEnumerable<JsonElement> Itens(JsonElement objeto, string nome) =>
        Campo(objeto, nome) is { ValueKind: JsonValueKind.Array } lista ? lista.EnumerateArray() : [];

    private IaException ForaDoCombinado(string modelo)
    {
        RespostaInesperada(modelo);
        return new IaException(MotivoDaIa.RespostaInvalida);
    }

    [LoggerMessage(
        Level = LogLevel.Information, Message = "Gemini {Modelo} respondeu {Status} em {Duracao} ms.")]
    private partial void Respondeu(string modelo, int status, long duracao);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Gemini {Modelo} não respondeu em {Duracao} ms: {Motivo}.")]
    private partial void SemResposta(string modelo, string motivo, long duracao);

    [LoggerMessage(
        Level = LogLevel.Warning, Message = "Gemini {Modelo} respondeu fora do formato pedido.")]
    private partial void RespostaInesperada(string modelo);
}
