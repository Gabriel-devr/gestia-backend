using System.Net;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Plataforma.Domain.Auditoria;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Equipes;

public sealed class MembrosTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private const string PessoaInvalida = "Escolha uma pessoa ativa da empresa.";
    private const string JaEMembro = "Esta pessoa já faz parte da equipe.";
    private const string SemDiretor =
        "A equipe não pode ficar sem diretor. Adicione outro antes de encerrar este vínculo.";

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lista_a_direcao_primeiro_e_diz_quem_pode_ter_a_senha_trocada()
    {
        var empresa = await api.CriarEmpresaAsync();
        var igor = await empresa.PessoaAsync("Igor");
        var zelia = await empresa.PessoaAsync("Zélia");
        var icaro = await empresa.PessoaAsync("Ícaro", ativa: false);
        var marina = await empresa.PessoaAsync("Marina");
        var equipe = await empresa.EquipeAsync(
            "Compras",
            (marina, PapelEquipe.Colaborador), (icaro, PapelEquipe.Colaborador),
            (zelia, PapelEquipe.Diretor), (igor, PapelEquipe.Diretor));
        // Marina colabora aqui, mas dirige outra equipe: só o Admin troca a senha dela.
        await empresa.EquipeAsync("Jurídico", (marina, PapelEquipe.Diretor));
        var endereco = $"/api/equipes/{equipe}/membros";

        await (await api.LerAsync(endereco, await TokenAsync(igor))).ConferirJsonAsync(Lista(false, true));
        await (await api.LerAsync(endereco, await TokenAsync(empresa.Admin)))
            .ConferirJsonAsync(Lista(true, true));

        string Lista(bool aosDiretores, bool aoColaborador) => new JsonArray(
            Membro(igor, "Diretor", aosDiretores),
            Membro(zelia, "Diretor", aosDiretores),
            Membro(icaro, "Colaborador", aoColaborador),
            Membro(marina, "Colaborador", aosDiretores)).ToJsonString();
    }

    [Fact]
    public async Task Encerra_o_vinculo_tira_o_acesso_e_permite_voltar()
    {
        var empresa = await api.CriarEmpresaAsync();
        var beatriz = await empresa.PessoaAsync("Beatriz");
        var rafael = await empresa.PessoaAsync("Rafael");
        var equipe = await empresa.EquipeAsync(
            "Compras", (beatriz, PapelEquipe.Diretor), (rafael, PapelEquipe.Colaborador));
        var (daBeatriz, doRafael) = (await TokenAsync(beatriz), await TokenAsync(rafael));
        Assert.Equal("Colaborador", await PapelEmMeAsync());

        Assert.Equal(
            HttpStatusCode.NoContent, (await EncerrarAsync(daBeatriz, equipe, rafael)).StatusCode);
        Assert.Null(await PapelEmMeAsync());
        await (await EncerrarAsync(daBeatriz, equipe, rafael)).ConferirRecusaAsync(
            HttpStatusCode.NotFound, "Não encontrado", "Este vínculo não existe.");

        var volta = await AdicionarAsync(daBeatriz, equipe, rafael, "Diretor");
        var corpo = await volta.LerCorpoAsync(HttpStatusCode.Created);
        await volta.ConferirJsonAsync(
            Membro(rafael, "Diretor", false, corpo.GetProperty("entrouEm").GetString()).ToJsonString());
        Assert.True(corpo.GetProperty("entrouEm").GetDateTimeOffset() > Exemplos.Agora);
        Assert.Equal("Diretor", await PapelEmMeAsync());
        await (await AdicionarAsync(daBeatriz, equipe, rafael, "Colaborador"))
            .ConferirRecusaAsync(HttpStatusCode.Conflict, "Conflito", JaEMembro);

        // Uma linha só, reaberta, com o autor de cada passo no registro.
        await using var escopo = api.Banco.Abrir(empresa.Id);
        Assert.Null((await escopo.Banco.MembrosEquipe.SingleAsync(
            m => m.EquipeId == equipe && m.UsuarioId == rafael.Id, Cancelamento)).SaiuEm);
        var registros = await escopo.Banco.LogsAuditoria
            .Where(l => l.EntidadeId == equipe && l.Acao == AcaoAuditoria.Alterou)
            .OrderBy(l => l.CriadoEm)
            .ToListAsync(Cancelamento);
        Assert.Equal(2, registros.Count);
        Assert.All(registros, r =>
        {
            Assert.Equal(beatriz.Id, r.UsuarioId);
            Assert.Equal($"{rafael.Id}", (string?)JsonNode.Parse(r.Dados)!["usuarioId"]);
        });
        Assert.Null(JsonNode.Parse(registros[0].Dados)!["papel"]);
        Assert.Equal("Diretor", (string?)JsonNode.Parse(registros[1].Dados)!["papel"]!["depois"]);

        async Task<string?> PapelEmMeAsync()
        {
            var eu = await (await api.LerAsync("/api/me", doRafael)).LerCorpoAsync();
            return eu.GetProperty("equipes").EnumerateArray()
                .Select(e => e.GetProperty("papel").GetString()).SingleOrDefault();
        }
    }

    [Fact]
    public async Task So_entra_pessoa_ativa_da_empresa_e_com_papel()
    {
        var empresa = await api.CriarEmpresaAsync();
        var equipe = await empresa.EquipeAsync("Compras");
        var ana = await empresa.PessoaAsync("Ana");
        var desativada = await empresa.PessoaAsync("Desativada", ativa: false);
        var deFora = await (await api.CriarEmpresaAsync()).PessoaAsync("De fora");
        var token = await TokenAsync(empresa.Admin);

        await (await api.PostarAsync($"/api/equipes/{equipe}/membros", token: token))
            .ConferirCamposAsync(("usuarioId", PessoaInvalida), ("papel", "Escolha o papel."));
        foreach (var pessoa in new[] { desativada, deFora, empresa.Admin })
        {
            await (await AdicionarAsync(token, equipe, pessoa, "Diretor"))
                .ConferirCamposAsync(("usuarioId", PessoaInvalida));
        }

        foreach (var papel in new[] { "diretor", "1", "Diretor, Colaborador" })
        {
            await (await AdicionarAsync(token, equipe, ana, papel))
                .ConferirCamposAsync(("papel", "Escolha o papel."));
        }

        await using var escopo = api.Banco.Abrir(empresa.Id);
        Assert.False(await escopo.Banco.MembrosEquipe.AnyAsync(Cancelamento));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Pessoa_incluida_ao_mesmo_tempo_por_outro_pedido_da_409(bool voltando)
    {
        var empresa = await api.CriarEmpresaAsync();
        var ana = await empresa.PessoaAsync("Ana");
        var equipe = await empresa.EquipeAsync(
            "Compras", voltando ? [(ana, PapelEquipe.Colaborador)] : []);
        var token = await TokenAsync(empresa.Admin);
        if (voltando)
        {
            Assert.Equal(
                HttpStatusCode.NoContent, (await EncerrarAsync(token, equipe, ana)).StatusCode);
        }

        await using var outro = api.Banco.Abrir(empresa.Id);
        var processo = await outro.FixarConexaoAsync();
        await using var transacao = await outro.Banco.Database.BeginTransactionAsync(Cancelamento);
        if (voltando)
        {
            (await outro.Banco.MembrosEquipe.SingleAsync(Cancelamento))
                .Reabrir(PapelEquipe.Diretor, Exemplos.Agora);
        }
        else
        {
            outro.Banco.Add(new MembroEquipe(equipe, ana.Id, PapelEquipe.Diretor, Exemplos.Agora));
        }

        await outro.Banco.SaveChangesAsync(Cancelamento);

        var pedido = AdicionarAsync(token, equipe, ana, "Colaborador");
        await api.Banco.EsperarParadosPorAsync(processo, 1);
        await transacao.CommitAsync(Cancelamento);

        await (await pedido).ConferirRecusaAsync(HttpStatusCode.Conflict, "Conflito", JaEMembro);
    }

    [Fact]
    public async Task Ultimo_diretor_ativo_nao_sai()
    {
        var empresa = await api.CriarEmpresaAsync();
        var ana = await empresa.PessoaAsync("Ana");
        var bia = await empresa.PessoaAsync("Bia");
        // Desativada não consegue entrar para dirigir, então não substitui ninguém.
        var desativada = await empresa.PessoaAsync("Desativada", ativa: false);
        var equipe = await empresa.EquipeAsync(
            "Compras",
            (ana, PapelEquipe.Diretor), (desativada, PapelEquipe.Diretor),
            (bia, PapelEquipe.Colaborador));
        var token = await TokenAsync(ana);

        await (await EncerrarAsync(token, equipe, ana))
            .ConferirRecusaAsync(HttpStatusCode.Conflict, "Conflito", SemDiretor);
        await (await EncerrarAsync(await TokenAsync(empresa.Admin), equipe, ana))
            .ConferirRecusaAsync(HttpStatusCode.Conflict, "Conflito", SemDiretor);
        // Com Ana na direção, a desativada e a colaboradora podem sair.
        Assert.Equal(
            HttpStatusCode.NoContent, (await EncerrarAsync(token, equipe, desativada)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await EncerrarAsync(token, equipe, bia)).StatusCode);
        // Com outra na direção, Ana também sai, e perde o acesso na hora.
        await AdicionarAsync(token, equipe, bia, "Diretor");
        Assert.Equal(HttpStatusCode.NoContent, (await EncerrarAsync(token, equipe, ana)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await api.LerAsync($"/api/equipes/{equipe}/membros", token)).StatusCode);
    }

    [Fact]
    public async Task Diretor_desativado_so_sai_quando_ha_outro_ativo()
    {
        var empresa = await api.CriarEmpresaAsync();
        var ana = await empresa.PessoaAsync("Ana");
        var caio = await empresa.PessoaAsync("Caio", ativa: false);
        var davi = await empresa.PessoaAsync("Davi", ativa: false);
        var equipe = await empresa.EquipeAsync(
            "Compras", (caio, PapelEquipe.Diretor), (davi, PapelEquipe.Diretor));
        var token = await TokenAsync(empresa.Admin);

        await (await EncerrarAsync(token, equipe, caio))
            .ConferirRecusaAsync(HttpStatusCode.Conflict, "Conflito", SemDiretor);

        await AdicionarAsync(token, equipe, ana, "Diretor");
        Assert.Equal(HttpStatusCode.NoContent, (await EncerrarAsync(token, equipe, caio)).StatusCode);
    }

    [Fact]
    public async Task Dois_diretores_retirados_juntos_deixam_um()
    {
        var empresa = await api.CriarEmpresaAsync();
        var ana = await empresa.PessoaAsync("Ana");
        var bia = await empresa.PessoaAsync("Bia");
        var equipe = await empresa.EquipeAsync(
            "Compras", (ana, PapelEquipe.Diretor), (bia, PapelEquipe.Diretor));
        // Uma tira a outra: as duas passam pela autorização antes de qualquer saída valer.
        var (daAna, daBia) = (await TokenAsync(ana), await TokenAsync(bia));
        await using var trava = api.Banco.Abrir();
        var processo = await trava.FixarConexaoAsync();
        await using var transacao = await trava.Banco.Database.BeginTransactionAsync(Cancelamento);
        await trava.Banco.TravarEquipeAsync(equipe, Cancelamento);

        var pedidos = new[] { EncerrarAsync(daAna, equipe, bia), EncerrarAsync(daBia, equipe, ana) };
        await api.Banco.EsperarParadosPorAsync(processo, 2);
        await transacao.CommitAsync(Cancelamento);

        await ConferirUmaSaidaAsync(empresa, equipe, await Task.WhenAll(pedidos));
    }

    [Fact]
    public async Task Saidas_simultaneas_sem_ensaio_tambem_deixam_um_diretor()
    {
        var empresa = await api.CriarEmpresaAsync();
        var token = await TokenAsync(empresa.Admin);
        for (var i = 0; i < 10; i++)
        {
            var ana = await empresa.PessoaAsync("Ana");
            var bia = await empresa.PessoaAsync("Bia");
            var equipe = await empresa.EquipeAsync(
                $"Equipe {i}", (ana, PapelEquipe.Diretor), (bia, PapelEquipe.Diretor));

            var respostas = await Task.WhenAll(
                EncerrarAsync(token, equipe, ana), EncerrarAsync(token, equipe, bia));

            await ConferirUmaSaidaAsync(empresa, equipe, respostas);
        }
    }

    private async Task ConferirUmaSaidaAsync(
        EmpresaDeTeste empresa, Guid equipe, HttpResponseMessage[] respostas)
    {
        Assert.Equal(
            [HttpStatusCode.NoContent, HttpStatusCode.Conflict],
            respostas.Select(r => r.StatusCode).Order());
        await using var escopo = api.Banco.Abrir(empresa.Id);
        Assert.Equal(1, await escopo.Banco.MembrosEquipe.CountAsync(
            m => m.EquipeId == equipe && m.SaiuEm == null, Cancelamento));
    }

    private static JsonObject Membro(
        Usuario pessoa, string papel, bool pode, string? entrouEm = "2026-12-22T12:00:00.000Z") => new()
        {
            ["usuarioId"] = pessoa.Id,
            ["nome"] = pessoa.Nome,
            ["email"] = pessoa.Email,
            ["papel"] = papel,
            ["ativo"] = pessoa.Ativo,
            ["entrouEm"] = entrouEm,
            ["podeRedefinirSenha"] = pode,
        };

    private async Task<string> TokenAsync(Usuario pessoa) =>
        (await api.AbrirSessaoAsync(pessoa)).Token;

    private Task<HttpResponseMessage> AdicionarAsync(
        string token, Guid equipe, Usuario pessoa, string papel) =>
        api.PostarAsync(
            $"/api/equipes/{equipe}/membros", new { usuarioId = pessoa.Id, papel }, token: token);

    private Task<HttpResponseMessage> EncerrarAsync(string token, Guid equipe, Usuario pessoa) =>
        api.EnviarAsync(
            HttpMethod.Delete, $"/api/equipes/{equipe}/membros/{pessoa.Id}", token: token);
}
