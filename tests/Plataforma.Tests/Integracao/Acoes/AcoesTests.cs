using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Plataforma.Domain.Acoes;
using Plataforma.Domain.Auditoria;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Acoes;

public sealed class AcoesTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private const string NinguemDaEquipe = "Escolha alguém da equipe.";
    private const string SemPrazo = "Informe o prazo.";
    private const string DecisaoNaoServe = "Só uma decisão aprovada desta equipe pode gerar ações.";

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Acao_nasce_aberta_com_os_nomes_e_a_decisao_de_origem()
    {
        var cena = await CriarCenaAsync();
        var decisao = Exemplos.Decisao(cena.Equipe, cena.Rafael.Id, "Origem");
        decisao.Aprovar(cena.Beatriz.Id, null, Exemplos.Agora);
        await GravarAsync(cena, decisao);

        var resposta = await CriarAsync(cena, new
        {
            titulo = " Enviar o aditivo ",
            descricao = " Com a minuta. ",
            responsavelId = cena.Rafael.Id,
            prazo = "2099-12-31",
            decisaoId = decisao.Id,
        });

        var corpo = await resposta.LerCorpoAsync(HttpStatusCode.Created);
        var criadoEm = corpo.GetProperty("criadoEm").GetString();
        await resposta.ConferirJsonAsync(JsonSerializer.Serialize(new
        {
            id = corpo.GetProperty("id").GetGuid(),
            equipeId = cena.Equipe,
            equipeNome = "Compras",
            titulo = "Enviar o aditivo",
            descricao = "Com a minuta.",
            decisao = new { id = decisao.Id, titulo = "Origem" },
            responsavel = new { id = cena.Rafael.Id, nome = "Rafael" },
            criadaPor = new { id = cena.Beatriz.Id, nome = "Beatriz" },
            prazo = "2099-12-31",
            status = "Aberta",
            concluidaEm = (string?)null,
            criadoEm,
        }));
        Assert.EndsWith("Z", criadoEm);
    }

    [Fact]
    public async Task Sem_decisao_a_acao_e_avulsa()
    {
        var cena = await CriarCenaAsync();

        // O Diretor também pode ser o responsável.
        var corpo = await (await CriarAsync(
                cena, new { titulo = "Avulsa", responsavelId = cena.Beatriz.Id, prazo = "2099-12-31" }))
            .LerCorpoAsync(HttpStatusCode.Created);

        Assert.Equal(JsonValueKind.Null, corpo.GetProperty("decisao").ValueKind);
        Assert.Equal("", corpo.GetProperty("descricao").GetString());
    }

    [Fact]
    public async Task Acao_invalida_traz_todas_as_falhas_juntas()
    {
        var cena = await CriarCenaAsync();

        await (await CriarAsync(cena, null)).ConferirCamposAsync(
            ("titulo", "Informe o título."), ("responsavelId", NinguemDaEquipe), ("prazo", SemPrazo));
        await (await CriarAsync(cena, new
        {
            titulo = new string('a', 201),
            descricao = new string('a', 2001),
            responsavelId = "rafael",
            prazo = "2020-01-01",
            decisaoId = "",
        })).ConferirCamposAsync(
            ("titulo", "Use no máximo 200 caracteres."),
            ("descricao", "Use no máximo 2000 caracteres."),
            ("responsavelId", NinguemDaEquipe),
            ("prazo", "O prazo não pode estar no passado."),
            ("decisaoId", DecisaoNaoServe));
        foreach (var prazo in new[] { "2099-02-31", "31/12/2099", "2099-1-1", "2099-12-31T00:00:00Z", " " })
        {
            await (await CriarAsync(
                    cena, new { titulo = "Ação", responsavelId = cena.Rafael.Id, prazo }))
                .ConferirCamposAsync(("prazo", SemPrazo));
        }

        await using var escopo = api.Banco.Abrir(cena.Empresa.Id);
        Assert.False(await escopo.Banco.Acoes.AnyAsync(Cancelamento));
    }

    [Fact]
    public async Task Responsavel_e_alguem_ativo_que_esta_hoje_na_equipe()
    {
        var cena = await CriarCenaAsync();
        var desativada = await cena.Empresa.PessoaAsync("Desativada", ativa: false);
        var saiu = await cena.Empresa.PessoaAsync("Saiu");
        var deOutra = await cena.Empresa.PessoaAsync("De outra");
        await cena.Empresa.EquipeAsync("Jurídico", (deOutra, PapelEquipe.Colaborador));
        var vinculoEncerrado = new MembroEquipe(
            cena.Equipe, saiu.Id, PapelEquipe.Colaborador, Exemplos.Agora);
        vinculoEncerrado.Encerrar(Exemplos.Agora);
        await GravarAsync(
            cena, vinculoEncerrado,
            new MembroEquipe(cena.Equipe, desativada.Id, PapelEquipe.Colaborador, Exemplos.Agora));
        var deFora = await (await api.CriarEmpresaAsync()).PessoaAsync("De fora");

        foreach (var pessoa in new[] { desativada, saiu, deOutra, deFora, cena.Empresa.Admin })
        {
            await (await CriarAsync(
                    cena, new { titulo = "Ação", responsavelId = pessoa.Id, prazo = "2099-12-31" }))
                .ConferirCamposAsync(("responsavelId", NinguemDaEquipe));
        }
    }

    [Fact]
    public async Task So_decisao_aprovada_da_mesma_equipe_gera_acao()
    {
        var cena = await CriarCenaAsync();
        var outra = await cena.Empresa.EquipeAsync("Jurídico");
        var pendente = Exemplos.Decisao(cena.Equipe, cena.Rafael.Id);
        var rejeitada = Exemplos.Decisao(cena.Equipe, cena.Rafael.Id);
        rejeitada.Rejeitar(cena.Beatriz.Id, "Não.", Exemplos.Agora);
        var daOutra = Exemplos.Decisao(outra, cena.Rafael.Id);
        daOutra.Aprovar(cena.Beatriz.Id, null, Exemplos.Agora);
        await GravarAsync(cena, pendente, rejeitada, daOutra);

        foreach (var decisao in new[] { pendente.Id, rejeitada.Id, daOutra.Id, Guid.NewGuid() })
        {
            await (await CriarAsync(cena, new
            {
                titulo = "Ação",
                responsavelId = cena.Rafael.Id,
                prazo = "2099-12-31",
                decisaoId = decisao,
            })).ConferirCamposAsync(("decisaoId", DecisaoNaoServe));
        }
    }

    [Fact]
    public async Task Lista_por_prazo_e_filtra_por_status_e_por_responsavel()
    {
        var cena = await CriarCenaAsync();
        var longe = Exemplos.Acao(cena.Equipe, cena.Rafael.Id, cena.Beatriz.Id, "Longe", Dia(20));
        var perto = Exemplos.Acao(cena.Equipe, cena.Beatriz.Id, cena.Beatriz.Id, "Perto", Dia(10));
        var meio = Exemplos.Acao(cena.Equipe, cena.Rafael.Id, cena.Beatriz.Id, "Meio", Dia(15));
        meio.MudarStatus(StatusAcao.Cancelada, Exemplos.Agora);
        var outra = await cena.Empresa.EquipeAsync("Jurídico");
        await GravarAsync(
            cena, longe, perto, meio, Exemplos.Acao(outra, cena.Rafael.Id, cena.Beatriz.Id));

        Assert.Equal(["Perto", "Meio", "Longe"], await ListarAsync(""));
        Assert.Equal(["Perto", "Meio", "Longe"], await ListarAsync("?status=&responsavelId="));
        Assert.Equal(["Perto", "Longe"], await ListarAsync("?status=Aberta"));
        Assert.Equal(["Meio", "Longe"], await ListarAsync($"?responsavelId={cena.Rafael.Id}"));
        Assert.Equal(["Meio"], await ListarAsync($"?status=Cancelada&responsavelId={cena.Rafael.Id}"));
        foreach (var desconhecido in new[]
        {
            "?status=aberta", "?status=0", "?responsavelId=rafael", $"?responsavelId={Guid.NewGuid()}",
        })
        {
            Assert.Empty(await ListarAsync(desconhecido));
        }

        async Task<IEnumerable<string?>> ListarAsync(string filtro) =>
            await TitulosAsync(await api.LerAsync(cena.Endereco + filtro, cena.DoRafael));
    }

    [Fact]
    public async Task Prazos_iguais_saem_sempre_na_mesma_ordem()
    {
        var cena = await CriarCenaAsync();
        var acoes = Enumerable.Range(0, 5)
            .Select(_ => Exemplos.Acao(cena.Equipe, cena.Rafael.Id, cena.Beatriz.Id)).ToArray();
        await GravarAsync(cena, [.. acoes]);

        var lidas = await (await api.LerAsync(cena.Endereco, cena.DoRafael)).LerCorpoAsync();

        // Como texto: é a ordem do banco, e a comparação de Guid no .NET é outra.
        Assert.Equal(
            acoes.Select(a => $"{a.Id}").Order(StringComparer.Ordinal),
            lidas.EnumerateArray().Select(a => a.GetProperty("id").GetString()));
    }

    [Fact]
    public async Task Minhas_acoes_sao_as_das_equipes_de_que_a_pessoa_ainda_participa()
    {
        var cena = await CriarCenaAsync();
        var projetos = await cena.Empresa.EquipeAsync(
            "Projetos", (cena.Rafael, PapelEquipe.Colaborador));
        var antiga = await cena.Empresa.EquipeAsync("Antiga", (cena.Rafael, PapelEquipe.Colaborador));
        var concluida = Exemplos.Acao(cena.Equipe, cena.Rafael.Id, cena.Beatriz.Id, "Concluída", Dia(5));
        concluida.MudarStatus(StatusAcao.Concluida, Exemplos.Agora);
        await GravarAsync(
            cena,
            Exemplos.Acao(cena.Equipe, cena.Rafael.Id, cena.Beatriz.Id, "De Compras", Dia(20)),
            Exemplos.Acao(projetos, cena.Rafael.Id, cena.Beatriz.Id, "De Projetos", Dia(10)),
            Exemplos.Acao(antiga, cena.Rafael.Id, cena.Beatriz.Id, "Da antiga", Dia(1)),
            Exemplos.Acao(cena.Equipe, cena.Beatriz.Id, cena.Beatriz.Id, "Da Beatriz", Dia(1)),
            concluida);
        await api.MudarComoAsync(cena.Empresa.Id, async banco => (await banco.MembrosEquipe
            .SingleAsync(m => m.EquipeId == antiga, Cancelamento)).Encerrar(Exemplos.Agora));

        Assert.Equal(["Concluída", "De Projetos", "De Compras"], await ListarAsync(cena.DoRafael));
        Assert.Empty(await ListarAsync((await api.AbrirSessaoAsync(cena.Empresa.Admin)).Token));

        async Task<IEnumerable<string?>> ListarAsync(string token) =>
            await TitulosAsync(await api.LerAsync("/api/acoes/minhas", token));
    }

    [Fact]
    public async Task Concluir_grava_a_data_e_qualquer_mudanca_pode_ser_desfeita()
    {
        var cena = await CriarCenaAsync();
        var acao = await NovaAcaoAsync(cena, cena.Rafael);

        var concluida = await MudarAsync("Concluida");
        Assert.InRange(
            concluida.GetProperty("concluidaEm").GetDateTimeOffset(),
            api.Relogio.GetUtcNow().AddMinutes(-1), api.Relogio.GetUtcNow());
        // Repetir devolve a mesma ação, com a mesma data.
        Assert.Equal(concluida.GetRawText(), (await MudarAsync("Concluida")).GetRawText());
        foreach (var status in new[] { "Aberta", "Cancelada", "EmAndamento" })
        {
            var corpo = await MudarAsync(status);
            Assert.Equal(status, corpo.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, corpo.GetProperty("concluidaEm").ValueKind);
        }

        async Task<JsonElement> MudarAsync(string status) =>
            await (await MudarStatusAsync(cena, acao, status, cena.DoRafael)).LerCorpoAsync();
    }

    [Fact]
    public async Task O_Colaborador_so_muda_as_proprias_e_o_Diretor_muda_todas()
    {
        var cena = await CriarCenaAsync();
        var daBeatriz = await NovaAcaoAsync(cena, cena.Beatriz);
        var doRafael = await NovaAcaoAsync(cena, cena.Rafael);

        // De outra pessoa vem antes do status que não existe.
        foreach (var status in new[] { "EmAndamento", "Parada" })
        {
            await (await MudarStatusAsync(cena, daBeatriz, status, cena.DoRafael)).ConferirRecusaAsync(
                HttpStatusCode.Forbidden, "Sem permissão", "Você só atualiza as ações atribuídas a você.");
        }

        await (await MudarStatusAsync(cena, doRafael, "EmAndamento", cena.DaBeatriz)).LerCorpoAsync();
        foreach (var status in new[] { "Parada", "aberta", "0", "", null })
        {
            await (await MudarStatusAsync(cena, doRafael, status, cena.DoRafael))
                .ConferirCamposAsync(("status", "Status inválido."));
        }
    }

    [Fact]
    public async Task Acao_de_outra_equipe_ou_empresa_nao_existe()
    {
        var cena = await CriarCenaAsync();
        var outra = await cena.Empresa.EquipeAsync("Jurídico");
        var daOutra = Exemplos.Acao(outra, cena.Rafael.Id, cena.Beatriz.Id);
        await GravarAsync(cena, daOutra);
        var deFora = await CriarCenaAsync();
        var alheia = await NovaAcaoAsync(deFora, deFora.Rafael);

        foreach (var id in new[] { daOutra.Id, alheia, Guid.NewGuid() })
        {
            await (await MudarStatusAsync(cena, id, "Concluida", cena.DaBeatriz)).ConferirRecusaAsync(
                HttpStatusCode.NotFound, "Não encontrado", "Esta ação não existe.");
        }
    }

    [Theory]
    [InlineData("Concluida", "Cancelada")]
    [InlineData("Concluida", "Concluida")]
    [InlineData("EmAndamento", "Concluida")]
    public async Task Duas_mudancas_simultaneas_valem_uma_depois_da_outra(string uma, string outra)
    {
        var cena = await CriarCenaAsync();
        var acao = await NovaAcaoAsync(cena, cena.Rafael);
        await using var trava = api.Banco.Abrir();
        var processo = await trava.FixarConexaoAsync();
        await using var transacao = await trava.Banco.Database.BeginTransactionAsync(Cancelamento);
        await trava.Banco.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM gestia."Acao" WHERE "Id" = {acao} FOR UPDATE""", Cancelamento);

        var pedidos = new[]
        {
            MudarStatusAsync(cena, acao, uma, cena.DaBeatriz),
            MudarStatusAsync(cena, acao, outra, cena.DoRafael),
        };
        await api.Banco.EsperarParadosPorAsync(processo, 2);
        await transacao.CommitAsync(Cancelamento);

        Assert.All(
            await Task.WhenAll(pedidos), r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        await using var escopo = api.Banco.Abrir(cena.Empresa.Id);
        var gravada = await escopo.Banco.Acoes.SingleAsync(Cancelamento);
        Assert.Contains($"{gravada.Status}", new[] { uma, outra });
        Assert.Equal(gravada.Status == StatusAcao.Concluida, gravada.ConcluidaEm is not null);
        // Cada mudança que valeu deixou o seu registro. Repetir o mesmo status não é mudança.
        Assert.Equal(
            uma == outra ? 1 : 2,
            await escopo.Banco.LogsAuditoria.CountAsync(
                l => l.EntidadeId == acao && l.Acao == AcaoAuditoria.Alterou,
                Cancelamento));
    }

    private static DateOnly Dia(int dia) => new(2099, 1, dia);

    private static async Task<IEnumerable<string?>> TitulosAsync(HttpResponseMessage resposta) =>
        (await resposta.LerCorpoAsync())
            .EnumerateArray().Select(a => a.GetProperty("titulo").GetString());

    private async Task<Cena> CriarCenaAsync()
    {
        var empresa = await api.CriarEmpresaAsync();
        var beatriz = await empresa.PessoaAsync("Beatriz");
        var rafael = await empresa.PessoaAsync("Rafael");
        var equipe = await empresa.EquipeAsync(
            "Compras", (beatriz, PapelEquipe.Diretor), (rafael, PapelEquipe.Colaborador));
        return new(
            empresa, beatriz, rafael, equipe,
            (await api.AbrirSessaoAsync(beatriz)).Token, (await api.AbrirSessaoAsync(rafael)).Token);
    }

    private Task GravarAsync(Cena cena, params object[] entidades) =>
        api.Banco.GravarComEmpresaAsync(cena.Empresa.Id, entidades);

    private async Task<Guid> NovaAcaoAsync(Cena cena, Usuario responsavel)
    {
        var acao = Exemplos.Acao(cena.Equipe, responsavel.Id, cena.Beatriz.Id);
        await GravarAsync(cena, acao);
        return acao.Id;
    }

    private Task<HttpResponseMessage> CriarAsync(Cena cena, object? dados) =>
        api.PostarAsync(cena.Endereco, dados, token: cena.DaBeatriz);

    private Task<HttpResponseMessage> MudarStatusAsync(
        Cena cena, Guid acao, string? status, string token) =>
        api.EnviarAsync(
            HttpMethod.Patch, $"{cena.Endereco}/{acao}/status", new { status }, token: token);

    /// <param name="Beatriz">Dirige a equipe.</param>
    /// <param name="Rafael">Colaborador.</param>
    private sealed record Cena(
        EmpresaDeTeste Empresa,
        Usuario Beatriz,
        Usuario Rafael,
        Guid Equipe,
        string DaBeatriz,
        string DoRafael)
    {
        public string Endereco => $"/api/equipes/{Equipe}/acoes";
    }
}
