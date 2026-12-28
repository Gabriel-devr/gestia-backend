using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Plataforma.Application.Comum;
using Plataforma.Infrastructure.Seed;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Decisoes;

/// <summary>Da pergunta ao relatório, com as pessoas da demonstração. Cada teste mexe no que é só dele.</summary>
public sealed class FluxoTests(ApiDaDemonstracao api) : IClassFixture<ApiDaDemonstracao>
{
    private const string Beatriz = "beatriz.lemos";
    private const string Rafael = "rafael.nunes";
    private const string Marina = "marina.couto";
    private const string Helena = "helena.prado";

    private static readonly string Compras = $"/api/equipes/{Ids.Equipe.Compras}";
    private static readonly string Juridico = $"/api/equipes/{Ids.Equipe.Juridico}";

    private readonly IRelogio _relogio = api.Api.Services.GetRequiredService<IRelogio>();

    [Fact]
    public async Task Da_pergunta_ao_relatorio()
    {
        var consulta = await (await PostarAsync(
                Rafael, $"{Compras}/consultas", new { pergunta = "Quem aprova um aditivo de contrato?" }))
            .LerCorpoAsync(HttpStatusCode.Created);
        var fontes = consulta.GetProperty("citacoes").EnumerateArray()
            .Select(c => c.GetProperty("trechoId").GetGuid()).ToList();
        Assert.Equal(2, fontes.Count);

        var proposta = await (await ProporAsync(Rafael, fontes, consulta.GetProperty("id").GetGuid()))
            .LerCorpoAsync(HttpStatusCode.Created);
        Assert.Equal("AguardandoAprovacao", proposta.GetProperty("status").GetString());
        Assert.Equal("Compras", proposta.GetProperty("equipeNome").GetString());
        Assert.Equal("Rafael Nunes", Nome(proposta, "propostaPor"));
        Assert.Equal(
            fontes,
            proposta.GetProperty("fontes").EnumerateArray().Select(f => f.GetProperty("trechoId").GetGuid()));

        var id = proposta.GetProperty("id").GetGuid();
        var aprovada = await (await PostarAsync(
            Beatriz, $"{Compras}/decisoes/{id}/aprovar", new { comentario = "Pode seguir." })).LerCorpoAsync();
        Assert.Equal("Aprovada", aprovada.GetProperty("status").GetString());
        Assert.Equal("Beatriz Lemos", Nome(aprovada, "avaliadaPor"));
        Assert.Equal("Pode seguir.", aprovada.GetProperty("comentarioAvaliacao").GetString());

        var acao = await (await CriarAcaoAsync(Ids.Pessoa.Rafael, 3, id)).LerCorpoAsync(HttpStatusCode.Created);
        Assert.Equal("Rafael Nunes", Nome(acao, "responsavel"));
        Assert.Equal("Beatriz Lemos", Nome(acao, "criadaPor"));
        Assert.Equal(id, acao.GetProperty("decisao").GetProperty("id").GetGuid());
        var minhas = await (await LerAsync(Rafael, "/api/acoes/minhas")).LerCorpoAsync();
        Assert.Contains(
            acao.GetProperty("id").GetGuid(),
            minhas.EnumerateArray().Select(a => a.GetProperty("id").GetGuid()));

        var concluida = await (await MudarStatusAsync(
            Rafael, acao.GetProperty("id").GetGuid(), "Concluida")).LerCorpoAsync();
        Assert.NotEqual(JsonValueKind.Null, concluida.GetProperty("concluidaEm").ValueKind);

        api.Api.Ia.NoLlm = _ => Task.FromResult(JsonSerializer.Serialize(new
        {
            decisoes = "O gestor aprova aditivos menores. [1]",
            acoes = "Foi concluído: atualizar o cartaz do balcão.",
            documentos = "",
        }));
        var relatorio = await (await PostarAsync(
                Beatriz,
                $"{Compras}/relatorios",
                new { periodoInicio = _relogio.Hoje.AddDays(-1), periodoFim = _relogio.Hoje }))
            .LerCorpoAsync(HttpStatusCode.Created);
        Assert.Contains(
            "atualizar o cartaz do balcão", relatorio.GetProperty("conteudoMarkdown").GetString());
        Assert.Contains(
            relatorio.GetProperty("fontes")[0].GetProperty("trechoId").GetGuid(), fontes);
        Assert.Equal(1, relatorio.GetProperty("numeros").GetProperty("acoesConcluidas").GetInt32());
    }

    /// <summary>O dia 1º de dezembro dos exemplos fica 21 dias antes do "hoje" deles.</summary>
    [Fact]
    public async Task Relatorio_do_Juridico_conta_o_mes_dos_exemplos()
    {
        api.Api.Ia.NoLlm = _ => Task.FromResult(
            """{ "decisoes": "A equipe tratou de contratos.", "acoes": "", "documentos": "" }""");

        var relatorio = await (await PostarAsync(
                Marina,
                $"{Juridico}/relatorios",
                new { periodoInicio = _relogio.Hoje.AddDays(-21), periodoFim = _relogio.Hoje }))
            .LerCorpoAsync(HttpStatusCode.Created);

        Assert.Equal(
            """
            {"decisoesPropostas":6,"decisoesAprovadas":3,"decisoesAguardando":3,"acoes":7,"acoesConcluidas":1,"acoesAtrasadas":2,"documentosEnviados":2}
            """,
            relatorio.GetProperty("numeros").GetRawText());
    }

    /// <summary>O modelo pode levar mais de um minuto. Até lá, o banco fica livre.</summary>
    [Fact]
    public async Task Nenhuma_transacao_fica_aberta_enquanto_o_modelo_escreve_o_relatorio()
    {
        object? abertas = null;
        api.Api.Ia.NoLlm = async parar =>
        {
            // O banco é só desta classe, e os testes dela não rodam juntos.
            await using var conexao = await api.Banco.ConectarAsync(comoDono: true);
            await using var comando = new NpgsqlCommand(
                """
                SELECT count(*) FROM pg_stat_activity
                WHERE datname = current_database() AND pid <> pg_backend_pid() AND xact_start IS NOT NULL
                  AND backend_type = 'client backend'
                """,
                conexao);
            abertas = await comando.ExecuteScalarAsync(parar);
            return """{ "decisoes": "A equipe tratou de contratos.", "acoes": "", "documentos": "" }""";
        };

        await (await PostarAsync(
                Marina,
                $"{Juridico}/relatorios",
                new { periodoInicio = _relogio.Hoje.AddDays(-21), periodoFim = _relogio.Hoje }))
            .LerCorpoAsync(HttpStatusCode.Created);

        Assert.Equal(0L, abertas);
    }

    [Fact]
    public async Task Quem_propos_nao_avalia_mesmo_sendo_a_unica_na_direcao()
    {
        // "Revisar a minuta padrão", da Marina.
        foreach (var avaliacao in new[] { "aprovar", "rejeitar" })
        {
            var corpo = await (await PostarAsync(
                    Marina, $"{Juridico}/decisoes/{Ids.De(613)}/{avaliacao}", new { comentario = "x" }))
                .LerCorpoAsync(HttpStatusCode.Forbidden);
            Assert.Equal("proponente_nao_avalia", corpo.GetProperty("codigo").GetString());
        }
    }

    [Fact]
    public async Task Colaborador_e_Admin_nao_aprovam_e_o_Admin_tambem_nao_propoe()
    {
        var aprovar = $"{Compras}/decisoes/{Ids.De(601)}/aprovar";

        // A Marina dirige o Jurídico, mas em Compras é Colaboradora.
        foreach (var pessoa in new[] { Helena, Marina, Rafael })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await PostarAsync(pessoa, aprovar)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await ProporAsync(Helena, [])).StatusCode);
    }

    [Fact]
    public async Task Acao_nasce_so_de_decisao_aprovada_com_prazo_futuro_e_para_alguem_da_equipe()
    {
        await (await CriarAcaoAsync(Ids.Pessoa.Rafael, 1, Ids.De(602))).ConferirCamposAsync(
            ("decisaoId", "Só uma decisão aprovada desta equipe pode gerar ações."));
        await (await CriarAcaoAsync(Ids.Pessoa.Rafael, -1)).ConferirCamposAsync(
            ("prazo", "O prazo não pode estar no passado."));
        await (await CriarAcaoAsync(Ids.Pessoa.Camila, 1)).ConferirCamposAsync(
            ("responsavelId", "Escolha alguém da equipe."));
    }

    [Fact]
    public async Task O_Colaborador_so_mexe_nas_proprias_acoes_e_nao_cria()
    {
        var propria = await (await MudarStatusAsync(Rafael, Ids.De(701), "EmAndamento")).LerCorpoAsync();

        Assert.Equal("EmAndamento", propria.GetProperty("status").GetString());
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await MudarStatusAsync(Rafael, Ids.De(706), "EmAndamento")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await PostarAsync(Rafael, $"{Compras}/acoes", new { })).StatusCode);
    }

    [Fact]
    public async Task Encerrar_o_vinculo_tira_o_acesso_na_hora_mas_deixa_o_historico()
    {
        var membros = $"{Compras}/membros";
        // O Tiago propôs uma decisão e responde por uma ação. A sessão dele continua a mesma.
        const string tiago = "tiago.moraes";
        await (await LerAsync(tiago, $"{Compras}/decisoes")).LerCorpoAsync();

        var saida = await api.EnviarAsync(
            HttpMethod.Delete, $"{membros}/{Ids.Pessoa.Tiago}", token: await api.TokenAsync(Beatriz));
        Assert.Equal(HttpStatusCode.NoContent, saida.StatusCode);

        foreach (var lista in new[] { "decisoes", "acoes", $"decisoes/{Ids.De(605)}" })
        {
            await (await LerAsync(tiago, $"{Compras}/{lista}")).ConferirRecusaAsync(
                HttpStatusCode.Forbidden, "Sem permissão", "Seu papel não permite esta ação.");
        }

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await MudarStatusAsync(tiago, Ids.De(706), "Concluida")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ProporAsync(tiago, [])).StatusCode);
        Assert.Equal(0, (await (await LerAsync(tiago, "/api/acoes/minhas")).LerCorpoAsync()).GetArrayLength());
        // Para quem ficou, o que ele fez continua lá, com o nome dele.
        var decisao = await (await LerAsync(Beatriz, $"{Compras}/decisoes/{Ids.De(605)}")).LerCorpoAsync();
        Assert.Equal("Tiago Moraes", Nome(decisao, "propostaPor"));
        var acoes = await (await LerAsync(
            Beatriz, $"{Compras}/acoes?responsavelId={Ids.Pessoa.Tiago}")).LerCorpoAsync();
        Assert.Equal("Tiago Moraes", Nome(Assert.Single(acoes.EnumerateArray()), "responsavel"));

        var volta = new { usuarioId = Ids.Pessoa.Tiago, papel = "Colaborador" };
        await (await PostarAsync(Beatriz, membros, volta)).LerCorpoAsync(HttpStatusCode.Created);
        await (await LerAsync(tiago, $"{Compras}/decisoes")).LerCorpoAsync();
        Assert.Equal(1, (await (await LerAsync(tiago, "/api/acoes/minhas")).LerCorpoAsync()).GetArrayLength());
        Assert.Equal(HttpStatusCode.Conflict, (await PostarAsync(Beatriz, membros, volta)).StatusCode);
    }

    private static string? Nome(JsonElement item, string campo) =>
        item.GetProperty(campo).GetProperty("nome").GetString();

    private async Task<HttpResponseMessage> LerAsync(string pessoa, string endereco) =>
        await api.LerAsync(endereco, await api.TokenAsync(pessoa));

    private async Task<HttpResponseMessage> PostarAsync(
        string pessoa, string endereco, object? corpo = null) =>
        await api.PostarAsync(endereco, corpo, token: await api.TokenAsync(pessoa));

    private Task<HttpResponseMessage> ProporAsync(
        string pessoa, IEnumerable<Guid> trechoIds, Guid? consultaOrigemId = null) =>
        PostarAsync(pessoa, $"{Compras}/decisoes", new
        {
            titulo = "Título",
            contexto = "Contexto",
            alternativas = "",
            justificativa = "Porque sim",
            trechoIds,
            consultaOrigemId,
        });

    private Task<HttpResponseMessage> CriarAcaoAsync(Guid responsavelId, int dias, Guid? decisaoId = null) =>
        PostarAsync(Beatriz, $"{Compras}/acoes", new
        {
            titulo = "Atualizar o cartaz do balcão",
            descricao = "",
            responsavelId,
            prazo = _relogio.Hoje.AddDays(dias),
            decisaoId,
        });

    private async Task<HttpResponseMessage> MudarStatusAsync(string pessoa, Guid acao, string status) =>
        await api.EnviarAsync(
            HttpMethod.Patch, $"{Compras}/acoes/{acao}/status", new { status },
            token: await api.TokenAsync(pessoa));
}
