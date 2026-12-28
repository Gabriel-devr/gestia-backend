using System.Net.Http.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.Net.Http.Headers;
using Plataforma.Api.Seguranca;

namespace Plataforma.Tests.Apoio;

/// <summary>O par de tokens que uma resposta entregou.</summary>
public sealed record SessaoDeTeste(string Token, string Cookie)
{
    public Guid Id => Guid.Parse(new JsonWebToken(Token).GetClaim(Declaracoes.Sessao).Value);

    public static async Task<SessaoDeTeste> LerAsync(HttpResponseMessage resposta)
    {
        Assert.True(resposta.IsSuccessStatusCode, $"Veio {resposta.StatusCode}.");
        var corpo = await resposta.Content.ReadFromJsonAsync<Corpo>(
            TestContext.Current.CancellationToken);
        return new SessaoDeTeste(corpo!.Token, CookieDe(resposta)!.Value.ToString());
    }

    public static SetCookieHeaderValue? CookieDe(HttpResponseMessage resposta) =>
        resposta.Headers.TryGetValues(HeaderNames.SetCookie, out var valores)
            ? SetCookieHeaderValue.ParseList([.. valores])
                .Single(c => c.Name == CookieDeRenovacao.Nome)
            : null;

    private sealed record Corpo(string Token);
}
