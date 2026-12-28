using System.Net;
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

    public static async Task ConferirJsonAsync(this HttpResponseMessage resposta, string esperado)
    {
        var texto = await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(texto)),
            $"Esperado: {esperado}\nRecebido: {texto}");
    }
}
