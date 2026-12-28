using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Plataforma.Domain.Auditoria;
using Plataforma.Domain.Consultas;
using Plataforma.Domain.Decisoes;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;
using Plataforma.Tests.Integracao.Assistente;

namespace Plataforma.Tests.Integracao.Decisoes;

public sealed class DecisoesTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private const string NaoExiste = "Esta decisão não existe.";
    private const string JaAvaliada = "Esta decisão já foi avaliada.";
    private const string FonteDeFora = "Uma das fontes não pertence a esta equipe.";
    private const string OrigemDeFora = "A pergunta de origem não existe nesta equipe.";

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Proposta_nasce_aguardando_com_as_fontes_na_ordem_enviada()
    {
        var cena = await CriarCenaAsync();
        var trechos = await IndexarAsync(cena, "Primeiro.", "Segundo.");
        var pergunta = await PerguntarAsync(cena.Assistente);

        var resposta = await api.PostarAsync(
            cena.Endereco,
            new
            {
                titulo = " Exigir parecer ",
                contexto = " Dois contratos. ",
                alternativas = " Nenhuma. ",
                justificativa = " O manual pede. ",
                trechoIds = new[] { trechos[1].Id, trechos[0].Id, trechos[1].Id },
                consultaOrigemId = pergunta,
            },
            token: cena.Colaborador);

        var corpo = await resposta.LerCorpoAsync(HttpStatusCode.Created);
        var id = corpo.GetProperty("id").GetGuid();
        var criadoEm = corpo.GetProperty("criadoEm").GetString();
        await resposta.ConferirJsonAsync(JsonSerializer.Serialize(new
        {
            id,
            equipeId = cena.Equipe,
            equipeNome = "Compras",
            titulo = "Exigir parecer",
            contexto = "Dois contratos.",
            alternativas = "Nenhuma.",
            justificativa = "O manual pede.",
            status = "AguardandoAprovacao",
            propostaPor = new { id = cena.Assistente.Colaborador.Id, nome = "Rafael" },
            avaliadaPor = (object?)null,
            avaliadaEm = (string?)null,
            comentarioAvaliacao = (string?)null,
            consultaOrigemId = pergunta,
            fontes = new[]
            {
                Fonte(trechos[1], "Segundo.", ["Primeiro."], []),
                Fonte(trechos[0], "Primeiro.", [], ["Segundo."]),
            },
            criadoEm,
        }));
        Assert.EndsWith("Z", criadoEm);
        await (await api.LerAsync($"{cena.Endereco}/{id}", cena.Colaborador))
            .ConferirJsonAsync(corpo.GetRawText());

        object Fonte(TrechoDocumento trecho, string texto, string[] antes, string[] depois) => new
        {
            trechoId = trecho.Id,
            documentoId = trecho.DocumentoId,
            documentoTitulo = "Norma",
            tipo = "Norma",
            vigencia = "Vigente",
            substituidoPor = (object?)null,
            enviadoPor = new { id = cena.Assistente.Diretor.Id, nome = "Beatriz" },
            enviadoEm = "2026-12-22T12:00:00.000Z",
            pagina = 1,
            totalPaginas = 9,
            secao = "seção 1",
            trecho = texto,
            antes,
            depois,
        };
    }

    [Fact]
    public async Task O_que_e_opcional_pode_faltar_ou_vir_nulo()
    {
        var cena = await CriarCenaAsync();

        foreach (var dados in new object[]
        {
            new { titulo = "T", contexto = "C", justificativa = "J" },
            new
            {
                titulo = "T",
                contexto = "C",
                justificativa = "J",
                alternativas = (string?)null,
                trechoIds = (string[]?)null,
                consultaOrigemId = (string?)null,
            },
        })
        {
            var corpo = await (await api.PostarAsync(cena.Endereco, dados, token: cena.Diretor))
                .LerCorpoAsync(HttpStatusCode.Created);

            Assert.Equal("", corpo.GetProperty("alternativas").GetString());
            Assert.Equal(0, corpo.GetProperty("fontes").GetArrayLength());
            Assert.Equal(JsonValueKind.Null, corpo.GetProperty("consultaOrigemId").ValueKind);
        }
    }

    [Fact]
    public async Task Proposta_invalida_traz_todas_as_falhas_juntas()
    {
        var cena = await CriarCenaAsync();

        await (await api.PostarAsync(cena.Endereco, token: cena.Colaborador)).ConferirCamposAsync(
            ("titulo", "Informe o título."),
            ("contexto", "Descreva o contexto."),
            ("justificativa", "Explique a justificativa."));
        await (await api.PostarAsync(
            cena.Endereco,
            new
            {
                titulo = " ",
                contexto = new string('a', 5001),
                alternativas = new string('a', 5001),
                justificativa = new string('a', 5001),
                trechoIds = new[] { Guid.NewGuid() },
                consultaOrigemId = Guid.NewGuid(),
            },
            token: cena.Colaborador)).ConferirCamposAsync(
                ("titulo", "Informe o título."),
                ("contexto", "Use no máximo 5000 caracteres."),
                ("alternativas", "Use no máximo 5000 caracteres."),
                ("justificativa", "Use no máximo 5000 caracteres."),
                ("trechoIds", FonteDeFora),
                ("consultaOrigemId", OrigemDeFora));
        await (await ProporAsync(cena, new string('a', 201)))
            .ConferirCamposAsync(("titulo", "Use no máximo 200 caracteres."));
        await ProporAsync(cena, $" {new string('a', 200)} ", esperado: HttpStatusCode.Created);

        await using var escopo = api.Banco.Abrir(cena.Assistente.Empresa.Id);
        Assert.Equal(1, await escopo.Banco.Decisoes.CountAsync(Cancelamento));
    }

    [Fact]
    public async Task Fonte_e_pergunta_precisam_ser_da_mesma_equipe()
    {
        var cena = await CriarCenaAsync();
        var daEquipe = (await IndexarAsync(cena, "Texto."))[0].Id;
        var outra = await cena.Assistente.Empresa.EquipeAsync(
            "Jurídico", (cena.Assistente.Colaborador, PapelEquipe.Colaborador));
        var daOutra = (await IndexarAsync(cena, outra, "Texto."))[0].Id;
        var perguntaDaOutra = await PerguntarAsync(cena.Assistente with { Equipe = outra });
        var deFora = await CriarCenaAsync();
        var deOutraEmpresa = (await IndexarAsync(deFora, "Texto."))[0].Id;
        var perguntaDeFora = await PerguntarAsync(deFora.Assistente);

        foreach (var trecho in new[] { $"{daOutra}", $"{deOutraEmpresa}", "401", "", null })
        {
            await (await ProporAsync(cena, trechoIds: [$"{daEquipe}", trecho]))
                .ConferirCamposAsync(("trechoIds", FonteDeFora));
        }

        foreach (var pergunta in new[] { $"{perguntaDaOutra}", $"{perguntaDeFora}", "501", "" })
        {
            await (await ProporAsync(cena, consultaOrigemId: pergunta))
                .ConferirCamposAsync(("consultaOrigemId", OrigemDeFora));
        }
    }

    [Fact]
    public async Task Lista_so_as_da_equipe_e_filtra_por_status_e_por_quem_propos()
    {
        var cena = await CriarCenaAsync();
        var (rafael, beatriz) = (cena.Assistente.Colaborador, cena.Assistente.Diretor);
        var antiga = Exemplos.Decisao(cena.Equipe, rafael.Id, "Antiga");
        var nova = Exemplos.Decisao(cena.Equipe, beatriz.Id, "Nova", Exemplos.Agora.AddDays(2));
        var meio = Exemplos.Decisao(cena.Equipe, rafael.Id, "Meio", Exemplos.Agora.AddDays(1));
        meio.Aprovar(beatriz.Id, null, Exemplos.Agora.AddDays(2));
        var outra = await cena.Assistente.Empresa.EquipeAsync("Jurídico");
        await GravarAsync(cena, antiga, nova, meio, Exemplos.Decisao(outra, rafael.Id));

        Assert.Equal(["Nova", "Meio", "Antiga"], await ListarAsync(""));
        Assert.Equal(["Nova", "Meio", "Antiga"], await ListarAsync("?status=&propostaPorId="));
        Assert.Equal(["Nova", "Antiga"], await ListarAsync("?status=AguardandoAprovacao"));
        Assert.Equal(["Meio"], await ListarAsync("?status=Aprovada"));
        Assert.Equal(["Meio", "Antiga"], await ListarAsync($"?propostaPorId={rafael.Id}"));
        Assert.Equal(["Antiga"], await ListarAsync(
            $"?propostaPorId={rafael.Id}&status=AguardandoAprovacao"));
        Assert.Empty(await ListarAsync("?status=Rascunho"));
        foreach (var desconhecido in new[]
        {
            "?status=aprovada", "?status=2", "?propostaPorId=rafael", $"?propostaPorId={Guid.NewGuid()}",
        })
        {
            Assert.Empty(await ListarAsync(desconhecido));
        }

        async Task<IEnumerable<string?>> ListarAsync(string filtro) =>
            (await (await api.LerAsync(cena.Endereco + filtro, cena.Colaborador)).LerCorpoAsync())
                .EnumerateArray().Select(d => d.GetProperty("titulo").GetString());
    }

    [Fact]
    public async Task Decisao_de_outra_equipe_ou_empresa_nao_existe()
    {
        var cena = await CriarCenaAsync();
        var outra = await cena.Assistente.Empresa.EquipeAsync("Jurídico");
        var daOutra = Exemplos.Decisao(outra, cena.Assistente.Colaborador.Id);
        await GravarAsync(cena, daOutra);
        var deFora = await CriarCenaAsync();
        var alheia = Exemplos.Decisao(deFora.Equipe, deFora.Assistente.Colaborador.Id);
        await GravarAsync(deFora, alheia);

        foreach (var id in new[] { daOutra.Id, alheia.Id, Guid.NewGuid() })
        {
            await ConferirAsync(await api.LerAsync($"{cena.Endereco}/{id}", cena.Diretor));
            await ConferirAsync(await AvaliarAsync(cena, id, "aprovar"));
            await ConferirAsync(await AvaliarAsync(cena, id, "rejeitar"));
        }

        await using var escopo = api.Banco.Abrir(deFora.Assistente.Empresa.Id);
        Assert.Equal(
            StatusDecisao.AguardandoAprovacao,
            (await escopo.Banco.Decisoes.SingleAsync(Cancelamento)).Status);

        static Task ConferirAsync(HttpResponseMessage resposta) =>
            resposta.ConferirRecusaAsync(HttpStatusCode.NotFound, "Não encontrado", NaoExiste);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    [InlineData(" Pode seguir. ", "Pode seguir.")]
    public async Task Aprova_com_ou_sem_comentario(string? comentario, string? gravado)
    {
        var cena = await CriarCenaAsync();
        var decisao = await NovaDecisaoAsync(cena);

        // Sem comentário, o corpo inteiro falta.
        var corpo = await (await AvaliarAsync(
            cena, decisao, "aprovar", comentario is null ? null : new { comentario })).LerCorpoAsync();

        Assert.Equal("Aprovada", corpo.GetProperty("status").GetString());
        Assert.Equal(gravado, corpo.GetProperty("comentarioAvaliacao").GetString());
        Assert.Equal(
            JsonSerializer.Serialize(new { id = cena.Assistente.Diretor.Id, nome = "Beatriz" }),
            corpo.GetProperty("avaliadaPor").GetRawText());
        Assert.InRange(
            corpo.GetProperty("avaliadaEm").GetDateTimeOffset(),
            api.Relogio.GetUtcNow().AddMinutes(-1), api.Relogio.GetUtcNow());
    }

    [Fact]
    public async Task Rejeitar_exige_o_motivo_e_a_avaliacao_e_uma_so()
    {
        var cena = await CriarCenaAsync();
        var decisao = await NovaDecisaoAsync(cena);

        foreach (var vazio in new object?[] { null, new { comentario = " " } })
        {
            await (await AvaliarAsync(cena, decisao, "rejeitar", vazio))
                .ConferirCamposAsync(("comentario", "Explique o motivo da rejeição."));
        }

        var corpo = await (await AvaliarAsync(
            cena, decisao, "rejeitar", new { comentario = " Agora não. " })).LerCorpoAsync();
        Assert.Equal("Rejeitada", corpo.GetProperty("status").GetString());
        Assert.Equal("Agora não.", corpo.GetProperty("comentarioAvaliacao").GetString());

        // Já avaliada vem antes do comentário que falta.
        foreach (var avaliacao in new[] { "aprovar", "rejeitar" })
        {
            await (await AvaliarAsync(cena, decisao, avaliacao))
                .ConferirRecusaAsync(HttpStatusCode.Conflict, "Conflito", JaAvaliada);
        }
    }

    [Theory]
    [InlineData("aprovar")]
    [InlineData("rejeitar")]
    public async Task Comentario_tem_limite(string avaliacao)
    {
        var cena = await CriarCenaAsync();
        var decisao = await NovaDecisaoAsync(cena);

        await (await AvaliarAsync(cena, decisao, avaliacao, new { comentario = new string('a', 2001) }))
            .ConferirCamposAsync(("comentario", "Use no máximo 2000 caracteres."));
        await (await AvaliarAsync(cena, decisao, avaliacao, new { comentario = new string('a', 2000) }))
            .LerCorpoAsync();
    }

    [Fact]
    public async Task Quem_propos_nao_avalia_nem_dirigindo_a_equipe()
    {
        var cena = await CriarCenaAsync();
        var decisao = await NovaDecisaoAsync(cena, cena.Assistente.Diretor);

        foreach (var avaliacao in new[] { "aprovar", "rejeitar" })
        {
            await (await AvaliarAsync(cena, decisao, avaliacao)).ConferirProblemaAsync(
                HttpStatusCode.Forbidden,
                """
                {
                  "status": 403,
                  "title": "Sem permissão",
                  "detail": "Quem propôs a decisão não pode avaliá-la.",
                  "codigo": "proponente_nao_avalia"
                }
                """);
        }
    }

    [Theory]
    [InlineData("aprovar", "aprovar")]
    [InlineData("aprovar", "rejeitar")]
    [InlineData("rejeitar", "rejeitar")]
    public async Task Duas_avaliacoes_simultaneas_dao_um_200_e_um_409(string uma, string outra)
    {
        var cena = await CriarCenaAsync();
        var segundo = await cena.Assistente.Empresa.PessoaAsync("André");
        await GravarAsync(
            cena, new MembroEquipe(cena.Equipe, segundo.Id, PapelEquipe.Diretor, Exemplos.Agora));
        var token = (await api.AbrirSessaoAsync(segundo)).Token;
        var decisao = await NovaDecisaoAsync(cena);
        await using var trava = api.Banco.Abrir();
        var processo = await trava.FixarConexaoAsync();
        await using var transacao = await trava.Banco.Database.BeginTransactionAsync(Cancelamento);
        await trava.Banco.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM gestia."Decisao" WHERE "Id" = {decisao} FOR UPDATE""", Cancelamento);

        // Os dois leem a decisão ainda aguardando e param na hora de gravar.
        var pedidos = new[]
        {
            AvaliarAsync(cena, decisao, uma, new { comentario = "Beatriz" }),
            AvaliarAsync(cena, decisao, outra, new { comentario = "André" }, token),
        };
        await api.Banco.EsperarParadosPorAsync(processo, 2);
        await transacao.CommitAsync(Cancelamento);

        await ConferirUmaAvaliacaoAsync(cena, decisao, await Task.WhenAll(pedidos));
    }

    [Fact]
    public async Task Avaliacoes_simultaneas_sem_ensaio_tambem_contam_uma_vez()
    {
        var cena = await CriarCenaAsync();
        for (var i = 0; i < 10; i++)
        {
            var decisao = await NovaDecisaoAsync(cena);

            var respostas = await Task.WhenAll(
                AvaliarAsync(cena, decisao, "aprovar", new { comentario = "Sim" }),
                AvaliarAsync(cena, decisao, "rejeitar", new { comentario = "Não" }));

            await ConferirUmaAvaliacaoAsync(cena, decisao, respostas);
        }
    }

    /// <summary>Um 200 e um 409, e no banco só o que a resposta 200 disse.</summary>
    private async Task ConferirUmaAvaliacaoAsync(
        Cena cena, Guid decisao, HttpResponseMessage[] respostas)
    {
        var aceita = Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.OK);
        await Assert.Single(respostas, r => r != aceita)
            .ConferirRecusaAsync(HttpStatusCode.Conflict, "Conflito", JaAvaliada);
        var corpo = await aceita.LerCorpoAsync();

        await using var escopo = api.Banco.Abrir(cena.Assistente.Empresa.Id);
        var gravada = await escopo.Banco.Decisoes.SingleAsync(d => d.Id == decisao, Cancelamento);
        Assert.Equal(corpo.GetProperty("status").GetString(), $"{gravada.Status}");
        Assert.Equal(corpo.GetProperty("comentarioAvaliacao").GetString(), gravada.ComentarioAvaliacao);
        Assert.Equal(
            corpo.GetProperty("avaliadaPor").GetProperty("id").GetGuid(), gravada.AvaliadaPorId);
        var registro = await escopo.Banco.LogsAuditoria.SingleAsync(
            l => l.EntidadeId == decisao && l.Acao == AcaoAuditoria.Alterou, Cancelamento);
        Assert.Equal(gravada.AvaliadaPorId, registro.UsuarioId);
    }

    private async Task<Cena> CriarCenaAsync()
    {
        var assistente = await CenaDoAssistente.CriarAsync(api);
        return new(
            assistente,
            $"/api/equipes/{assistente.Equipe}/decisoes",
            (await api.AbrirSessaoAsync(assistente.Diretor)).Token);
    }

    private Task GravarAsync(Cena cena, params object[] entidades) =>
        api.Banco.GravarComEmpresaAsync(cena.Assistente.Empresa.Id, entidades);

    private async Task<Guid> NovaDecisaoAsync(Cena cena, Usuario? autor = null)
    {
        var decisao = Exemplos.Decisao(cena.Equipe, (autor ?? cena.Assistente.Colaborador).Id);
        await GravarAsync(cena, decisao);
        return decisao.Id;
    }

    private async Task<Guid> PerguntarAsync(CenaDoAssistente cena)
    {
        var consulta = new Consulta(
            cena.Equipe, cena.Colaborador.Id, "Pergunta?", "Resposta.", [], Exemplos.Agora);
        await api.Banco.GravarAsync(consulta);
        return consulta.Id;
    }

    private Task<List<TrechoDocumento>> IndexarAsync(Cena cena, params string[] textos) =>
        IndexarAsync(cena, cena.Equipe, textos);

    private async Task<List<TrechoDocumento>> IndexarAsync(Cena cena, Guid equipe, params string[] textos)
    {
        var documento = await cena.Assistente.IndexarAsync("Norma", textos, equipe: equipe);
        await using var escopo = api.Banco.Abrir(cena.Assistente.Empresa.Id);
        return await escopo.Banco.TrechosDocumento.Where(t => t.DocumentoId == documento.Id)
            .OrderBy(t => t.Ordem).ToListAsync(Cancelamento);
    }

    private async Task<HttpResponseMessage> ProporAsync(
        Cena cena,
        string titulo = "Título",
        string?[]? trechoIds = null,
        string? consultaOrigemId = null,
        HttpStatusCode esperado = HttpStatusCode.BadRequest)
    {
        var resposta = await api.PostarAsync(
            cena.Endereco,
            new { titulo, contexto = "C", justificativa = "J", trechoIds, consultaOrigemId },
            token: cena.Colaborador);
        Assert.Equal(esperado, resposta.StatusCode);
        return resposta;
    }

    private Task<HttpResponseMessage> AvaliarAsync(
        Cena cena, Guid decisao, string avaliacao, object? corpo = null, string? token = null) =>
        api.PostarAsync($"{cena.Endereco}/{decisao}/{avaliacao}", corpo, token: token ?? cena.Diretor);

    /// <param name="Diretor">Token da Beatriz.</param>
    private sealed record Cena(CenaDoAssistente Assistente, string Endereco, string Diretor)
    {
        public Guid Equipe => Assistente.Equipe;

        /// <summary>Token do Rafael.</summary>
        public string Colaborador => Assistente.Token;
    }
}
