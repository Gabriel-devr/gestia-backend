using System.Diagnostics;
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
    public async Task<float[]> DoDocumentoAsync(
        string titulo, string texto, CancellationToken cancelamento)
    {
        var modelo = opcoes.Value.ModeloEmbedding;
        using var resposta = await PedirAsync(
            HttpMethod.Post,
            $"/models/{modelo}:embedContent",
            modelo,
            new
            {
                content = new { parts = new[] { new { text = $"title: {titulo} | text: {texto}" } } },
                outputDimensionality = BlocoBusca.Dimensoes,
            },
            opcoes.Value.PrazoDoEmbedding,
            cancelamento);
        return LerVetor(resposta.RootElement) ?? throw ForaDoCombinado(modelo);
    }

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
                : throw new IaException(Classificar(resposta.StatusCode, texto));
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

    /// <summary>O 400 serve a chave inválida e a pedido malformado. Quem os separa é o corpo.</summary>
    private static MotivoDaIa Classificar(HttpStatusCode status, string corpo) => (int)status switch
    {
        408 => MotivoDaIa.TempoEsgotado,
        429 or >= 500 => MotivoDaIa.Indisponivel,
        401 or 402 or 403 or 404 => MotivoDaIa.Configuracao,
        400 when Motivos(corpo).Any(MotivosDeConfiguracao.Contains) => MotivoDaIa.Configuracao,
        _ => MotivoDaIa.PedidoRecusado,
    };

    /// <summary>
    /// O que o corpo de um erro diz em <c>code</c>, <c>status</c> e <c>details[].reason</c>. Conforme a
    /// rota, o erro vem em um objeto ou em uma lista com um objeto.
    /// </summary>
    private static List<string> Motivos(string corpo)
    {
        var motivos = new List<string>();
        try
        {
            using var json = JsonDocument.Parse(corpo);
            var raiz = json.RootElement;
            if (raiz.ValueKind == JsonValueKind.Array && raiz.GetArrayLength() > 0)
            {
                raiz = raiz[0];
            }

            if (Campo(raiz, "error") is not { } erro)
            {
                return motivos;
            }

            Acrescentar(Campo(erro, "code"));
            Acrescentar(Campo(erro, "status"));
            foreach (var detalhe in Itens(erro, "details"))
            {
                Acrescentar(Campo(detalhe, "reason"));
            }
        }
        catch (JsonException)
        {
            // Página de erro de um proxy, por exemplo. O status basta.
        }

        return motivos;

        void Acrescentar(JsonElement? valor)
        {
            if (valor is { ValueKind: JsonValueKind.String } texto)
            {
                motivos.Add(texto.GetString()!);
            }
        }
    }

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
        return new IaException(MotivoDaIa.PedidoRecusado);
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
