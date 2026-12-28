using System.Net;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Acesso;

/// <summary>Os dados de cada token são os de uma sessão aberta de verdade: só a fabricação muda.</summary>
public sealed class TokenDeAcessoTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private const string OutraChave = "outra-chave-com-tamanho-mais-que-suficiente-para-todos-os-hashes";

    // O HS512 exige chave maior que a dos testes. Esta não importa: ele é recusado antes.
    [Theory]
    [InlineData(ApiDeTeste.ChaveDoJwt, "gestia", SecurityAlgorithms.HmacSha256, 60, HttpStatusCode.OK)]
    [InlineData(OutraChave, "gestia", SecurityAlgorithms.HmacSha256, 60, HttpStatusCode.Unauthorized)]
    [InlineData(ApiDeTeste.ChaveDoJwt, "outro", SecurityAlgorithms.HmacSha256, 60, HttpStatusCode.Unauthorized)]
    [InlineData(ApiDeTeste.ChaveDoJwt, "gestia", SecurityAlgorithms.HmacSha256, -1, HttpStatusCode.Unauthorized)]
    [InlineData(ApiDeTeste.ChaveDoJwt, "gestia", SecurityAlgorithms.HmacSha256, null, HttpStatusCode.Unauthorized)]
    [InlineData(OutraChave, "gestia", SecurityAlgorithms.HmacSha512, 60, HttpStatusCode.Unauthorized)]
    [InlineData(null, "gestia", "none", 60, HttpStatusCode.Unauthorized)]
    public async Task So_vale_o_token_assinado_por_esta_api_e_no_prazo(
        string? chave, string emissor, string algoritmo, int? segundos, HttpStatusCode esperado)
    {
        var sessao = await api.AbrirSessaoAsync(await api.CriarPessoaAsync());
        var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(
            new SecurityTokenDescriptor
            {
                Issuer = emissor,
                Expires = segundos is { } s
                    ? api.Relogio.GetUtcNow().UtcDateTime.AddSeconds(s)
                    : null,
                Claims = new JsonWebToken(sessao.Token).Claims
                    .Where(c => c.Type is "sub" or "sid" or "org" or "papel")
                    .ToDictionary(c => c.Type, c => (object)c.Value),
                SigningCredentials = chave is null
                    ? null
                    : new SigningCredentials(
                        new SymmetricSecurityKey(Encoding.UTF8.GetBytes(chave)), algoritmo),
            });
        Assert.Equal(algoritmo, new JsonWebToken(token).Alg);

        Assert.Equal(esperado, await SituacaoAsync(token));
    }

    [Fact]
    public async Task Conteudo_trocado_invalida_a_assinatura()
    {
        var pessoa = await api.AbrirSessaoAsync(await api.CriarPessoaAsync());
        var super = await api.AbrirSessaoAsync(await api.CriarPessoaAsync(PapelSistema.SuperAdmin));
        var (uma, outra) = (pessoa.Token.Split('.'), super.Token.Split('.'));

        Assert.Equal(
            HttpStatusCode.Unauthorized, await SituacaoAsync($"{uma[0]}.{outra[1]}.{uma[2]}"));
        Assert.Equal(HttpStatusCode.Unauthorized, await SituacaoAsync($"{uma[0]}.{uma[1]}."));
    }

    [Fact]
    public async Task Leva_so_quem_e_e_a_sessao()
    {
        var pessoa = await api.CriarPessoaAsync(PapelSistema.Admin);
        var token = new JsonWebToken((await api.AbrirSessaoAsync(pessoa)).Token);

        Assert.Equal(
            ["exp", "iat", "iss", "org", "papel", "sid", "sub"],
            token.Claims.Select(c => c.Type).Order());
        Assert.Equal(pessoa.Id.ToString(), token.Subject);
        Assert.Equal(pessoa.OrganizacaoId.ToString(), token.GetClaim("org").Value);
        Assert.Equal("Admin", token.GetClaim("papel").Value);
    }

    [Fact]
    public async Task Vence_em_15_minutos_sem_dizer_o_motivo()
    {
        var sessao = await api.AbrirSessaoAsync(await api.CriarPessoaAsync());
        api.Relogio.Adiantar(TimeSpan.FromMinutes(14));
        Assert.Equal(HttpStatusCode.OK, await SituacaoAsync(sessao.Token));

        api.Relogio.Adiantar(TimeSpan.FromMinutes(1));

        var resposta = await api.LerAsync("/api/me", sessao.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.Equal("Bearer", resposta.Headers.WwwAuthenticate.ToString());
    }

    private async Task<HttpStatusCode> SituacaoAsync(string token) =>
        (await api.LerAsync("/api/me", token)).StatusCode;
}
