using System.Net;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Acesso;

public sealed class SessaoTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private const string SemSessao = """
        {
          "status": 401,
          "title": "Não autenticado",
          "detail": "Entre de novo para continuar."
        }
        """;

    private static readonly TimeSpan DepoisDaTolerancia =
        RefreshToken.ToleranciaDeReuso + TimeSpan.FromSeconds(1);

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Renovar_entrega_outro_par_da_mesma_sessao()
    {
        var pessoa = await api.CriarPessoaAsync();
        var primeira = await api.AbrirSessaoAsync(pessoa);

        var resposta = await api.RenovarAsync(primeira.Cookie);

        Assert.Equal(TimeSpan.FromDays(7), SessaoDeTeste.CookieDe(resposta)!.MaxAge);
        var segunda = await SessaoDeTeste.LerAsync(resposta);
        await resposta.ConferirJsonAsync($$"""
            {
              "token": "{{segunda.Token}}",
              "usuario": {
                "id": "{{pessoa.Id}}",
                "nome": "Pessoa",
                "email": "{{pessoa.Email}}",
                "papelSistema": "Usuario",
                "organizacaoId": "{{pessoa.OrganizacaoId}}"
              }
            }
            """);
        Assert.Equal(primeira.Id, segunda.Id);
        Assert.NotEqual(primeira.Cookie, segunda.Cookie);
        await ConferirAsync(HttpStatusCode.OK, segunda);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("inventado")]
    public async Task Sem_cookie_valido_nao_renova(string? cookie) =>
        await (await api.RenovarAsync(cookie))
            .ConferirProblemaAsync(HttpStatusCode.Unauthorized, SemSessao);

    [Fact]
    public async Task Duas_abas_renovando_juntas_seguem_na_sessao()
    {
        var pessoa = await api.CriarPessoaAsync();
        var sessao = await api.AbrirSessaoAsync(pessoa);
        await using var trava = api.Banco.Abrir();
        var processo = await trava.FixarConexaoAsync();
        await using var transacao = await trava.Banco.Database.BeginTransactionAsync(Cancelamento);
        await trava.Banco.TravarUsuarioAsync(pessoa.Id, TravaDeUsuario.Exclusiva, Cancelamento);

        var pedidos = new[] { api.RenovarAsync(sessao.Cookie), api.RenovarAsync(sessao.Cookie) };
        await api.Banco.EsperarParadosPorAsync(processo, 2);
        await transacao.CommitAsync(Cancelamento);
        var respostas = await Task.WhenAll(pedidos);

        var (uma, outra) = (
            await SessaoDeTeste.LerAsync(respostas[0]), await SessaoDeTeste.LerAsync(respostas[1]));
        Assert.NotEqual(uma.Cookie, outra.Cookie);
        Assert.Equal([sessao.Id, sessao.Id], [uma.Id, outra.Id]);
        Assert.Equal(HttpStatusCode.OK, (await api.RenovarAsync(uma.Cookie)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.RenovarAsync(outra.Cookie)).StatusCode);
    }

    [Fact]
    public async Task Reusar_um_token_antigo_encerra_a_sessao_inteira()
    {
        var pessoa = await api.CriarPessoaAsync();
        var copiada = await api.AbrirSessaoAsync(pessoa);
        var outraSessao = await api.AbrirSessaoAsync(pessoa);
        var atual = await SessaoDeTeste.LerAsync(await api.RenovarAsync(copiada.Cookie));
        await ConferirAsync(HttpStatusCode.OK, atual);
        api.Relogio.Adiantar(DepoisDaTolerancia);

        // Dois ao mesmo tempo, para um não ficar à espera do outro.
        var reusos = await Task.WhenAll(
            api.RenovarAsync(copiada.Cookie), api.RenovarAsync(copiada.Cookie));

        foreach (var reuso in reusos)
        {
            await reuso.ConferirProblemaAsync(HttpStatusCode.Unauthorized, SemSessao);
        }

        await ConferirAsync(HttpStatusCode.Unauthorized, atual);
        Assert.Equal(
            HttpStatusCode.Unauthorized, (await api.RenovarAsync(atual.Cookie)).StatusCode);
        await ConferirAsync(HttpStatusCode.OK, outraSessao);
    }

    [Fact]
    public async Task O_token_de_renovacao_vence_em_7_dias_desde_a_ultima_troca()
    {
        var sessao = await api.AbrirSessaoAsync(await api.CriarPessoaAsync());

        api.Relogio.Adiantar(TimeSpan.FromDays(6));
        var renovada = await SessaoDeTeste.LerAsync(await api.RenovarAsync(sessao.Cookie));
        api.Relogio.Adiantar(TimeSpan.FromDays(6));
        renovada = await SessaoDeTeste.LerAsync(await api.RenovarAsync(renovada.Cookie));
        api.Relogio.Adiantar(TimeSpan.FromDays(7));

        Assert.Equal(
            HttpStatusCode.Unauthorized, (await api.RenovarAsync(renovada.Cookie)).StatusCode);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Sair_encerra_a_sessao_e_apaga_o_cookie(bool comCookie, bool comToken)
    {
        var pessoa = await api.CriarPessoaAsync();
        var sessao = await api.AbrirSessaoAsync(pessoa);
        var outra = await api.AbrirSessaoAsync(pessoa);
        await ConferirAsync(HttpStatusCode.OK, sessao);

        var resposta = await api.PostarAsync(
            "/api/auth/sair",
            cookie: comCookie ? sessao.Cookie : null,
            token: comToken ? sessao.Token : null);

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        var cookie = SessaoDeTeste.CookieDe(resposta)!;
        Assert.Equal(("", "/api/auth"), (cookie.Value.ToString(), cookie.Path.ToString()));
        Assert.True(cookie.Expires < DateTimeOffset.UtcNow);
        await ConferirAsync(HttpStatusCode.Unauthorized, sessao);
        Assert.Equal(
            HttpStatusCode.Unauthorized, (await api.RenovarAsync(sessao.Cookie)).StatusCode);
        await ConferirAsync(HttpStatusCode.OK, outra);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("inventado")]
    public async Task Sair_sem_sessao_tambem_da_204(string? cookie)
    {
        var resposta = await api.PostarAsync("/api/auth/sair", cookie: cookie, token: cookie);

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
    }

    [Fact]
    public async Task Renovacao_no_meio_da_saida_nao_escapa()
    {
        var pessoa = await api.CriarPessoaAsync();
        var sessao = await api.AbrirSessaoAsync(pessoa);
        await using var saida = api.Banco.Abrir();
        var processo = await saida.FixarConexaoAsync();
        await using var transacao = await saida.Banco.Database.BeginTransactionAsync(Cancelamento);
        await saida.Banco.TravarUsuarioAsync(pessoa.Id, TravaDeUsuario.Exclusiva, Cancelamento);
        await RevogarAsync(saida.Banco, sessao);

        var renovacao = api.RenovarAsync(sessao.Cookie);
        await api.Banco.EsperarParadosPorAsync(processo, 1);
        await transacao.CommitAsync(Cancelamento);

        Assert.Equal(HttpStatusCode.Unauthorized, (await renovacao).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Desativar_a_conta_derruba_a_sessao_e_impede_renovar(bool comAviso)
    {
        var pessoa = await api.CriarPessoaAsync();
        var sessao = await api.AbrirSessaoAsync(pessoa);
        await ConferirAsync(HttpStatusCode.OK, sessao);

        await api.MudarAsync(async b => (await b.Usuarios
            .IgnoreQueryFilters([Filtros.Organizacao])
            .SingleAsync(u => u.Id == pessoa.Id, Cancelamento)).Desativar());

        await ConferirQuedaAsync(sessao, comAviso ? pessoa.Id : null);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Suspender_a_empresa_derruba_a_sessao_e_reativar_a_devolve(bool comAviso)
    {
        var pessoa = await api.CriarPessoaAsync();
        var sessao = await api.AbrirSessaoAsync(pessoa);
        await ConferirAsync(HttpStatusCode.OK, sessao);

        await MudarEmpresaAsync(pessoa, StatusOrganizacao.Suspensa);

        await ConferirQuedaAsync(sessao, comAviso ? pessoa.OrganizacaoId : null);

        // A recusa não gastou o token: ele volta a valer.
        await MudarEmpresaAsync(pessoa, StatusOrganizacao.Ativa);
        await ConferirAsync(HttpStatusCode.OK, sessao);
        Assert.Equal(HttpStatusCode.OK, (await api.RenovarAsync(sessao.Cookie)).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sessao_revogada_no_banco_deixa_de_valer(bool comAviso)
    {
        var sessao = await api.AbrirSessaoAsync(await api.CriarPessoaAsync());
        await ConferirAsync(HttpStatusCode.OK, sessao);

        await api.MudarAsync(b => RevogarAsync(b, sessao));

        await ConferirQuedaAsync(sessao, comAviso ? sessao.Id : null);
    }

    /// <summary>
    /// Com aviso, a queda é imediata. Sem ele, como em uma mudança feita direto no banco, a API ainda
    /// aceita a sessão por até um minuto, mas já não a renova.
    /// </summary>
    private async Task ConferirQuedaAsync(SessaoDeTeste sessao, Guid? avisado)
    {
        await (await api.RenovarAsync(sessao.Cookie))
            .ConferirProblemaAsync(HttpStatusCode.Unauthorized, SemSessao);
        if (avisado is { } id)
        {
            api.Esquecer(id);
        }
        else
        {
            await ConferirAsync(HttpStatusCode.OK, sessao);
            api.Relogio.Adiantar(TimeSpan.FromMinutes(1));
        }

        await (await api.LerAsync("/api/me", sessao.Token))
            .ConferirProblemaAsync(HttpStatusCode.Unauthorized, SemSessao);
    }

    private async Task ConferirAsync(HttpStatusCode esperado, SessaoDeTeste sessao) =>
        Assert.Equal(esperado, (await api.LerAsync("/api/me", sessao.Token)).StatusCode);

    private Task MudarEmpresaAsync(Usuario pessoa, StatusOrganizacao status) =>
        api.MudarAsync(async b => (await b.Organizacoes
            .IgnoreQueryFilters([Filtros.Organizacao])
            .SingleAsync(o => o.Id == pessoa.OrganizacaoId, Cancelamento)).AlterarStatus(status));

    private static Task RevogarAsync(IBanco banco, SessaoDeTeste sessao) => banco.RefreshTokens
        .IgnoreQueryFilters([Filtros.Organizacao])
        .Where(t => t.FamiliaId == sessao.Id)
        .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevogadoEm, Exemplos.Agora), Cancelamento);
}
