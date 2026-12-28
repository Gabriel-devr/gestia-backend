using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Plataforma.Tests.Apoio;

public static class Respostas
{
    /// <summary>Confere status, tipo de conteúdo e o corpo inteiro: campo a mais também reprova.</summary>
    public static async Task ConferirProblemaAsync(
        this HttpResponseMessage resposta, HttpStatusCode status, string corpo)
    {
        Assert.Equal(status, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        await resposta.ConferirJsonAsync(corpo);
    }

    /// <summary>Confere uma recusa que só tem status, título e mensagem.</summary>
    public static Task ConferirRecusaAsync(
        this HttpResponseMessage resposta, HttpStatusCode status, string titulo, string detalhe) =>
        resposta.ConferirProblemaAsync(status, JsonSerializer.Serialize(
            new { status = (int)status, title = titulo, detail = detalhe }));

    /// <summary>Confere um 400 com uma mensagem por campo. O detalhe é a primeira.</summary>
    public static Task ConferirCamposAsync(
        this HttpResponseMessage resposta, params (string Campo, string Mensagem)[] falhas) =>
        resposta.ConferirProblemaAsync(HttpStatusCode.BadRequest, JsonSerializer.Serialize(new
        {
            status = 400,
            title = "Dados inválidos",
            detail = falhas[0].Mensagem,
            errors = falhas.ToDictionary(f => f.Campo, f => new[] { f.Mensagem }),
        }));

    public static async Task<JsonElement> LerCorpoAsync(
        this HttpResponseMessage resposta, HttpStatusCode esperado = HttpStatusCode.OK)
    {
        var texto = await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(resposta.StatusCode == esperado, $"Veio {resposta.StatusCode}: {texto}");
        return JsonDocument.Parse(texto).RootElement;
    }

    public static async Task ConferirJsonAsync(this HttpResponseMessage resposta, string esperado)
    {
        var texto = await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(texto)),
            $"Esperado: {esperado}\nRecebido: {texto}");
    }
}
