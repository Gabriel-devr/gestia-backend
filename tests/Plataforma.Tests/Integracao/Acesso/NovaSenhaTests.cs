using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Acesso;

public sealed partial class NovaSenhaTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private const string SenhaNova = "trocada123";

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task O_link_troca_a_senha_e_encerra_as_sessoes()
    {
        var pessoa = await api.CriarPessoaAsync();
        var sessoes = new[]
        {
            await api.AbrirSessaoAsync(pessoa), await api.AbrirSessaoAsync(pessoa),
        };
        // Deixa as sessões em memória: a troca precisa valer mesmo assim.
        Assert.All(sessoes, s => Assert.Equal(HttpStatusCode.OK, Situacao(s)));
        var token = await PedirAsync(pessoa);

        var resposta = await RedefinirAsync(token);

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        Assert.All(sessoes, s => Assert.Equal(HttpStatusCode.Unauthorized, Situacao(s)));
        foreach (var sessao in sessoes)
        {
            Assert.Equal(
                HttpStatusCode.Unauthorized, (await api.RenovarAsync(sessao.Cookie)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.EntrarAsync(pessoa.Email)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK, (await api.EntrarAsync(pessoa.Email, SenhaNova)).StatusCode);

        await using var escopo = api.Banco.Abrir(pessoa.OrganizacaoId);
        var registro = await escopo.Banco.LogsAuditoria
            .SingleAsync(l => l.EntidadeId == pessoa.Id && l.Dados != "{}" && l.UsuarioId == null
                && EF.Functions.JsonContains(l.Dados, """{ "senhaRedefinida": true }"""),
                Cancelamento);
        Assert.Equal("""{"senhaRedefinida": true}""", registro.Dados);
    }

    [Fact]
    public async Task O_link_vale_uma_vez_e_derruba_os_outros()
    {
        var pessoa = await api.CriarPessoaAsync();
        var antigo = await PedirAsync(pessoa);
        var novo = await PedirAsync(pessoa, jaPedidos: 1);

        Assert.Equal(HttpStatusCode.NoContent, (await RedefinirAsync(novo)).StatusCode);

        await ConferirLinkVencidoAsync(await RedefinirAsync(novo));
        await ConferirLinkVencidoAsync(await RedefinirAsync(antigo));
    }

    [Fact]
    public async Task O_link_vence_em_uma_hora()
    {
        var pessoa = await api.CriarPessoaAsync();
        var token = await PedirAsync(pessoa);

        api.Relogio.Adiantar(TokenRedefinicaoSenha.Validade);

        await ConferirLinkVencidoAsync(await RedefinirAsync(token));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("inventado")]
    public async Task Link_inexistente_da_400_sem_campos(string? token) =>
        await ConferirLinkVencidoAsync(await RedefinirAsync(token));

    [Fact]
    public async Task Senha_fraca_da_400_no_campo_e_nao_gasta_o_link()
    {
        var pessoa = await api.CriarPessoaAsync();
        var token = await PedirAsync(pessoa);

        var fraca = await RedefinirAsync(token, "12345678");

        await fraca.ConferirProblemaAsync(HttpStatusCode.BadRequest, """
            {
              "status": 400,
              "title": "Dados inválidos",
              "detail": "Use pelo menos 8 caracteres, com letras e números.",
              "errors": { "novaSenha": ["Use pelo menos 8 caracteres, com letras e números."] }
            }
            """);
        Assert.Equal(HttpStatusCode.NoContent, (await RedefinirAsync(token)).StatusCode);
    }

    [Fact]
    public async Task Dois_pedidos_com_o_mesmo_link_trocam_a_senha_uma_vez()
    {
        var pessoa = await api.CriarPessoaAsync();
        var token = await PedirAsync(pessoa);
        await using var trava = api.Banco.Abrir();
        var processo = await trava.FixarConexaoAsync();
        await using var transacao = await trava.Banco.Database.BeginTransactionAsync(Cancelamento);
        await trava.Banco.TravarUsuarioAsync(pessoa.Id, TravaDeUsuario.Exclusiva, Cancelamento);

        // Os dois já acharam o link aberto quando a trava é solta.
        var pedidos = new[] { RedefinirAsync(token), RedefinirAsync(token, "terceira123") };
        await api.Banco.EsperarParadosPorAsync(processo, 2);
        await transacao.CommitAsync(Cancelamento);

        var status = (await Task.WhenAll(pedidos)).Select(r => r.StatusCode).Order();
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.BadRequest], status);
    }

    [Fact]
    public async Task O_pedido_responde_igual_exista_ou_nao_a_conta()
    {
        var ativa = await api.CriarPessoaAsync();
        var desativada = await api.CriarPessoaAsync(ativa: false);
        var super = await api.CriarPessoaAsync(PapelSistema.SuperAdmin);

        foreach (var email in new[] { Exemplos.EmailNovo(), desativada.Email, super.Email })
        {
            var resposta = await api.PostarAsync("/api/auth/esqueci-senha", new { email });
            Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        }

        // Os pedidos são atendidos em ordem: quando o desta conta sai, os de cima já passaram.
        await PedirAsync(ativa);
        await using var escopo = api.Banco.Abrir();
        Assert.False(await escopo.Banco.TokensRedefinicaoSenha
            .IgnoreQueryFilters([Filtros.Organizacao])
            .AnyAsync(
                t => t.UsuarioId == desativada.Id || t.UsuarioId == super.Id, Cancelamento));
    }

    [Fact]
    public async Task Email_invalido_da_400_no_campo()
    {
        var resposta = await api.PostarAsync("/api/auth/esqueci-senha");

        await resposta.ConferirProblemaAsync(HttpStatusCode.BadRequest, """
            {
              "status": 400,
              "title": "Dados inválidos",
              "detail": "Informe um e-mail válido.",
              "errors": { "email": ["Informe um e-mail válido."] }
            }
            """);
    }

    [Fact]
    public async Task O_banco_guarda_so_o_resumo_dos_tokens()
    {
        var pessoa = await api.CriarPessoaAsync();
        var sessao = await api.AbrirSessaoAsync(pessoa);
        var token = await PedirAsync(pessoa);

        await using var escopo = api.Banco.Abrir(pessoa.OrganizacaoId);
        var renovacao = await escopo.Banco.RefreshTokens.SingleAsync(Cancelamento);
        var senha = await escopo.Banco.TokensRedefinicaoSenha.SingleAsync(Cancelamento);

        Assert.Equal(Resumo(sessao.Cookie), renovacao.TokenHash);
        Assert.Equal(Resumo(token), senha.TokenHash);

        static string Resumo(string valor) => Convert.ToHexStringLower(
            System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(valor)));
    }

    private static Task ConferirLinkVencidoAsync(HttpResponseMessage resposta) =>
        resposta.ConferirProblemaAsync(HttpStatusCode.BadRequest, """
            {
              "status": 400,
              "title": "Dados inválidos",
              "detail": "Este link expirou ou já foi usado."
            }
            """);

    private HttpStatusCode Situacao(SessaoDeTeste sessao) =>
        api.LerAsync("/api/me", sessao.Token).GetAwaiter().GetResult().StatusCode;

    private Task<HttpResponseMessage> RedefinirAsync(string? token, string novaSenha = SenhaNova) =>
        api.PostarAsync("/api/auth/redefinir-senha", new { token, novaSenha });

    private async Task<string> PedirAsync(Usuario pessoa, int jaPedidos = 0)
    {
        var resposta = await api.PostarAsync(
            "/api/auth/esqueci-senha", new { email = pessoa.Email.ToUpperInvariant() });
        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        var linha = await api.Api.Log.EsperarAsync($"Link de nova senha de {pessoa.Id}", jaPedidos);
        return Link().Match(linha).Groups[1].Value;
    }

    [GeneratedRegex(@": https://gestia\.exemplo/redefinir-senha\?token=([\w-]{43})$")]
    private static partial Regex Link();
}
