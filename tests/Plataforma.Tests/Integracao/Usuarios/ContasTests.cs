using System.Net;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Acesso;
using Plataforma.Domain.Auditoria;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Usuarios;

/// <summary>Trocar a senha e a situação da conta de outra pessoa.</summary>
public sealed class ContasTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private const string SenhaNova = "trocada123";

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Senha_trocada_vale_na_hora_e_encerra_sessoes_e_links()
    {
        var empresa = await api.CriarEmpresaAsync();
        var beatriz = await empresa.PessoaAsync("Beatriz");
        var rafael = await empresa.PessoaAsync("Rafael");
        await empresa.EquipeAsync(
            "Compras", (beatriz, PapelEquipe.Diretor), (rafael, PapelEquipe.Colaborador));
        var link = TokenOpaco.Gerar();
        await api.Banco.GravarAsync(new TokenRedefinicaoSenha(
            rafael.Id, TokenOpaco.Resumir(link), api.Relogio.GetUtcNow()));
        var sessao = await api.AbrirSessaoAsync(rafael);
        Assert.Equal(
            HttpStatusCode.OK, (await api.LerAsync("/api/me", sessao.Token)).StatusCode);

        var resposta = await TrocarSenhaAsync(beatriz, rafael);

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        await ConferirQuedaAsync(sessao);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.EntrarAsync(rafael.Email)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.EntrarAsync(rafael.Email, SenhaNova)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await api.PostarAsync(
                "/api/auth/redefinir-senha", new { token = link, novaSenha = "outra12345" })).StatusCode);
        await ConferirRegistroAsync(empresa, rafael, beatriz, """{"senhaRedefinida": true}""");
    }

    [Fact]
    public async Task O_Diretor_so_alcanca_colaboradores_das_suas_equipes_que_nao_dirigem_nenhuma()
    {
        var empresa = await api.CriarEmpresaAsync();
        var beatriz = await empresa.PessoaAsync("Beatriz");
        var marina = await empresa.PessoaAsync("Marina");
        var rafael = await empresa.PessoaAsync("Rafael");
        var camila = await empresa.PessoaAsync("Camila");
        var saiu = await empresa.PessoaAsync("Saiu");
        var compras = await empresa.EquipeAsync(
            "Compras",
            (beatriz, PapelEquipe.Diretor), (marina, PapelEquipe.Colaborador),
            (rafael, PapelEquipe.Colaborador), (saiu, PapelEquipe.Colaborador));
        await empresa.EquipeAsync(
            "Jurídico", (marina, PapelEquipe.Diretor), (camila, PapelEquipe.Colaborador));
        await api.MudarComoAsync(empresa.Id, async b => (await b.MembrosEquipe
            .SingleAsync(m => m.EquipeId == compras && m.UsuarioId == saiu.Id, Cancelamento))
            .Encerrar(Exemplos.Agora));

        foreach (var (quem, alvo) in new[]
        {
            (beatriz, camila), (beatriz, empresa.Admin), (beatriz, saiu),
            // Marina colabora em Compras, que a Beatriz dirige, mas dirige o Jurídico.
            (beatriz, marina),
            // E é só colaboradora em Compras, onde estão os dois.
            (marina, beatriz), (marina, rafael),
            (rafael, camila),
        })
        {
            // A senha fraca não aparece antes da recusa.
            await (await TrocarSenhaAsync(quem, alvo, "1")).ConferirRecusaAsync(
                HttpStatusCode.Forbidden,
                "Sem permissão",
                "Você só redefine a senha de colaboradores das suas equipes que não dirigem nenhuma. "
                    + "Nos outros casos, fale com o Admin.");
        }

        Assert.Equal(HttpStatusCode.NoContent, (await TrocarSenhaAsync(beatriz, rafael)).StatusCode);
        foreach (var alvo in new[] { marina, beatriz, saiu })
        {
            Assert.Equal(
                HttpStatusCode.NoContent, (await TrocarSenhaAsync(empresa.Admin, alvo)).StatusCode);
        }
    }

    [Fact]
    public async Task Senha_recusa_quem_nao_existe_a_propria_e_a_fraca_nesta_ordem()
    {
        var empresa = await api.CriarEmpresaAsync();
        var ana = await empresa.PessoaAsync("Ana");
        var deFora = await (await api.CriarEmpresaAsync()).PessoaAsync("De fora");
        var superAdmin = await api.CriarPessoaAsync(PapelSistema.SuperAdmin);

        foreach (var alvo in new[] { deFora, superAdmin })
        {
            await (await TrocarSenhaAsync(empresa.Admin, alvo, "1")).ConferirRecusaAsync(
                HttpStatusCode.NotFound, "Não encontrado", "Esta pessoa não existe.");
        }

        foreach (var quem in new[] { empresa.Admin, ana })
        {
            await (await TrocarSenhaAsync(quem, quem, "1")).ConferirRecusaAsync(
                HttpStatusCode.Conflict,
                "Conflito",
                "Você não pode redefinir a própria senha por aqui. Use \"Esqueci a senha\".");
        }

        await (await TrocarSenhaAsync(empresa.Admin, ana, "1")).ConferirCamposAsync(
            ("novaSenha", "Use pelo menos 8 caracteres, com letras e números."));
        Assert.Equal(HttpStatusCode.OK, (await api.EntrarAsync(ana.Email)).StatusCode);
    }

    [Fact]
    public async Task Desativar_corta_o_acesso_e_reativar_deixa_entrar_de_novo()
    {
        var empresa = await api.CriarEmpresaAsync();
        var rafael = await empresa.PessoaAsync("Rafael");
        // Cortar o acesso do único diretor continua possível.
        var equipe = await empresa.EquipeAsync("Compras", (rafael, PapelEquipe.Diretor));
        var sessao = await api.AbrirSessaoAsync(rafael);
        Assert.Equal(
            HttpStatusCode.OK, (await api.LerAsync("/api/me", sessao.Token)).StatusCode);

        await (await MudarStatusAsync(empresa.Admin, rafael, false)).ConferirJsonAsync(Resposta(false));

        await ConferirQuedaAsync(sessao);
        var login = await (await api.EntrarAsync(rafael.Email)).LerCorpoAsync(HttpStatusCode.Forbidden);
        Assert.Equal("usuario_inativo", login.GetProperty("codigo").GetString());
        await ConferirRegistroAsync(
            empresa, rafael, empresa.Admin, """{"ativo": {"antes": true, "depois": false}}""");

        await (await MudarStatusAsync(empresa.Admin, rafael, true)).ConferirJsonAsync(Resposta(true));

        // A sessão antiga não volta: é preciso entrar.
        await ConferirQuedaAsync(sessao);
        Assert.Equal(HttpStatusCode.OK, (await api.EntrarAsync(rafael.Email)).StatusCode);

        string Resposta(bool ativo) => $$"""
            {
              "id": "{{rafael.Id}}", "nome": "Rafael", "email": "{{rafael.Email}}",
              "papelSistema": "Usuario", "ativo": {{(ativo ? "true" : "false")}},
              "criadoEm": "2026-12-22T12:00:00.000Z",
              "equipes": [{ "equipeId": "{{equipe}}", "nome": "Compras", "papel": "Diretor" }]
            }
            """;
    }

    [Fact]
    public async Task Status_recusa_quem_nao_existe_o_campo_vazio_e_a_propria_conta()
    {
        var empresa = await api.CriarEmpresaAsync();
        var deFora = await (await api.CriarEmpresaAsync()).PessoaAsync("De fora");

        await (await MudarStatusAsync(empresa.Admin, deFora, null)).ConferirRecusaAsync(
            HttpStatusCode.NotFound, "Não encontrado", "Esta pessoa não existe.");
        await (await MudarStatusAsync(empresa.Admin, empresa.Admin, null)).ConferirCamposAsync(
            ("ativo", "Informe se a pessoa fica ativa."));
        await (await MudarStatusAsync(empresa.Admin, empresa.Admin, false)).ConferirRecusaAsync(
            HttpStatusCode.Conflict, "Conflito", "Você não pode desativar a própria conta.");
        Assert.Equal(
            HttpStatusCode.OK, (await MudarStatusAsync(empresa.Admin, empresa.Admin, true)).StatusCode);
    }

    private async Task ConferirQuedaAsync(SessaoDeTeste sessao)
    {
        Assert.Equal(
            HttpStatusCode.Unauthorized, (await api.LerAsync("/api/me", sessao.Token)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized, (await api.RenovarAsync(sessao.Cookie)).StatusCode);
    }

    private async Task ConferirRegistroAsync(
        EmpresaDeTeste empresa, Usuario alvo, Usuario autor, string dados)
    {
        await using var escopo = api.Banco.Abrir(empresa.Id);
        var registro = await escopo.Banco.LogsAuditoria.SingleAsync(
            l => l.EntidadeId == alvo.Id && l.Acao == AcaoAuditoria.Alterou, Cancelamento);
        Assert.Equal(autor.Id, registro.UsuarioId);
        Assert.Equal(dados, registro.Dados);
    }

    private async Task<HttpResponseMessage> TrocarSenhaAsync(
        Usuario quem, Usuario alvo, string novaSenha = SenhaNova) =>
        await api.EnviarAsync(
            HttpMethod.Patch,
            $"/api/usuarios/{alvo.Id}/senha",
            new { novaSenha },
            token: (await api.AbrirSessaoAsync(quem)).Token);

    private async Task<HttpResponseMessage> MudarStatusAsync(
        Usuario quem, Usuario alvo, bool? ativo) =>
        await api.EnviarAsync(
            HttpMethod.Patch,
            $"/api/usuarios/{alvo.Id}/status",
            new { ativo },
            token: (await api.AbrirSessaoAsync(quem)).Token);
}
