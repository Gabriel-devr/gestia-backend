using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Plataforma.Domain.Consultas;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Assistente;

/// <summary>Histórico, sugestões e trechos citados.</summary>
public sealed class HistoricoTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Colaborador_ve_so_as_proprias_e_quem_dirige_ve_todas()
    {
        var cena = await CenaDoAssistente.CriarAsync(api);
        var antiga = await GravarAsync(cena, cena.Colaborador.Id, dias: 0);
        var nova = await GravarAsync(cena, cena.Colaborador.Id, dias: 2);
        var doDiretor = await GravarAsync(cena, cena.Diretor.Id, dias: 1);
        var diretor = (await api.AbrirSessaoAsync(cena.Diretor)).Token;
        var admin = (await api.AbrirSessaoAsync(cena.Empresa.Admin)).Token;

        Assert.Equal([nova, antiga], await ListarAsync(cena.Token));
        Assert.Equal([nova, doDiretor, antiga], await ListarAsync(diretor));
        Assert.Equal([nova, doDiretor, antiga], await ListarAsync(admin));
        await cena.LerAsync($"/{antiga}", diretor);
        await cena.LerAsync($"/{doDiretor}", admin);
        await ConferirQueNaoExisteAsync(cena, doDiretor);

        async Task<IEnumerable<Guid>> ListarAsync(string token) =>
            (await cena.LerAsync(token: token)).EnumerateArray().Select(c => c.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Consulta_de_outra_equipe_ou_empresa_nao_existe()
    {
        var cena = await CenaDoAssistente.CriarAsync(api);
        var outra = await cena.Empresa.EquipeAsync(
            "Jurídico", (cena.Colaborador, PapelEquipe.Colaborador));
        var deFora = await CenaDoAssistente.CriarAsync(api);

        await ConferirQueNaoExisteAsync(cena, Guid.NewGuid());
        await ConferirQueNaoExisteAsync(
            cena, await GravarAsync(cena with { Equipe = outra }, cena.Colaborador.Id));
        await ConferirQueNaoExisteAsync(cena, await GravarAsync(deFora, deFora.Colaborador.Id));
    }

    [Fact]
    public async Task Fonte_traz_o_titulo_e_ate_tres_vizinhos_da_mesma_pagina()
    {
        var cena = await CenaDoAssistente.CriarAsync(api);
        var norma = await cena.IndexarAsync("Norma",
        [
            (1, "#Título da outra página"), (1, "Da outra página."),
            (2, "Sem título."), (2, "#Primeiro título"), (2, "a."), (2, "b."), (2, "c."), (2, "d."),
            (2, "e."), (2, "f."), (2, "g."), (3, "Da página seguinte."),
        ]);
        var trechos = await TrechosDeAsync(cena, norma.Id);
        var id = await GravarAsync(cena, cena.Colaborador.Id, 0, trechos[7], trechos[4], trechos[2], trechos[9]);

        var citacoes = (await cena.LerAsync($"/{id}")).GetProperty("citacoes").EnumerateArray().ToList();

        Assert.Equal(
            [
                ("d.", "Primeiro título|b.|c.", "e.|f.|g."),
                ("a.", "Primeiro título", "b.|c.|d."),
                ("Sem título.", "", "Primeiro título|a.|b."),
                ("f.", "Primeiro título|d.|e.", "g."),
            ],
            citacoes.Select(c => (
                c.GetProperty("trecho").GetString(), Juntar(c, "antes"), Juntar(c, "depois"))));
        Assert.Equal([1, 2, 3, 4], citacoes.Select(c => c.GetProperty("ordem").GetInt32()));

        static string Juntar(JsonElement citacao, string campo) => string.Join(
            '|', citacao.GetProperty(campo).EnumerateArray().Select(t => t.GetString()));
    }

    [Fact]
    public async Task Fonte_mostra_a_situacao_de_hoje_e_a_versao_que_tomou_o_lugar()
    {
        var cena = await CenaDoAssistente.CriarAsync(api);
        var antigo = await cena.IndexarAsync("Política 2025", ["Texto."]);
        var id = await GravarAsync(
            cena, cena.Colaborador.Id, 0, (await TrechosDeAsync(cena, antigo.Id))[0]);
        var novo = await cena.Empresa.DocumentoAsync(
            cena.Equipe, cena.Diretor, "Política 2026", Exemplos.Agora.AddDays(1));
        await api.MudarComoAsync(cena.Empresa.Id, async banco =>
            (await banco.Documentos.SingleAsync(d => d.Id == novo.Id, Cancelamento)).Substituir(
                await banco.Documentos.SingleAsync(d => d.Id == antigo.Id, Cancelamento)));

        var citacao = (await cena.LerAsync($"/{id}")).GetProperty("citacoes")[0];

        Assert.Equal("Substituido", citacao.GetProperty("vigencia").GetString());
        Assert.Equal(
            """{"titulo":"Política 2026","em":"2026-12-23T12:00:00.000Z"}""",
            citacao.GetProperty("substituidoPor").GetRawText());
    }

    [Fact]
    public async Task Sugere_as_seis_mais_recentes_do_que_vale()
    {
        var cena = await CenaDoAssistente.CriarAsync(api);
        var norma = await cena.IndexarAsync("Norma", ["Texto."]);
        var revogado = await cena.IndexarAsync("Revogado", ["Texto."]);
        var naFila = await cena.Empresa.DocumentoAsync(cena.Equipe, cena.Diretor);
        await api.MudarComoAsync(cena.Empresa.Id, async banco =>
        {
            foreach (var documento in await banco.Documentos.ToListAsync(Cancelamento))
            {
                var quantas = documento.Id == norma.Id ? 7 : 1;
                banco.PerguntasSugeridas.AddRange(Enumerable.Range(1, quantas).Select(i =>
                    new PerguntaSugerida(
                        documento, $"{documento.Titulo} {i}?", Exemplos.Agora.AddMinutes(i))));
            }
        });
        await cena.MudarAsync(revogado.Id, d => d.Revogar());

        var sugestoes = await cena.LerAsync("/sugestoes");

        Assert.NotEqual(norma.Id, naFila.Id);
        Assert.Equal(
            Enumerable.Range(2, 6).Reverse().Select(i => $"Norma {i}?"),
            sugestoes.EnumerateArray().Select(s => s.GetString()));
    }

    [Fact]
    public async Task Trechos_citados_sao_os_das_proprias_consultas_sem_repetir()
    {
        var cena = await CenaDoAssistente.CriarAsync(api);
        var norma = await cena.IndexarAsync("Norma de Ação", ["Um.", "ÉPOCA de poda.", "Três."]);
        var outro = await cena.IndexarAsync("Manual", ["Quatro."]);
        var trechos = await TrechosDeAsync(cena, norma.Id);
        var doManual = (await TrechosDeAsync(cena, outro.Id))[0];
        await GravarAsync(cena, cena.Colaborador.Id, dias: 0, trechos[0], doManual);
        await GravarAsync(cena, cena.Colaborador.Id, dias: 1, trechos[1], trechos[0]);
        await GravarAsync(cena, cena.Diretor.Id, dias: 2, trechos[2]);

        Assert.Equal(["ÉPOCA de poda.", "Um.", "Quatro."], await ListarAsync(""));
        Assert.Equal(["ÉPOCA de poda.", "Um.", "Quatro."], await ListarAsync("?busca=%20"));
        Assert.Equal(["ÉPOCA de poda."], await ListarAsync("?busca=%20%C3%A9poca"));
        Assert.Equal(["ÉPOCA de poda.", "Um."], await ListarAsync("?busca=A%C3%87%C3%83O"));
        // O título e o trecho são procurados juntos, como no site.
        Assert.Equal(["Quatro."], await ListarAsync("?busca=manual%20quatro"));
        Assert.Empty(await ListarAsync("?busca=%25"));
        Assert.False((await cena.LerAsync("/trechos-citados"))[0].TryGetProperty("ordem", out _));

        async Task<IEnumerable<string?>> ListarAsync(string busca) =>
            (await cena.LerAsync($"/trechos-citados{busca}")).EnumerateArray()
                .Select(t => t.GetProperty("trecho").GetString());
    }

    private static async Task ConferirQueNaoExisteAsync(CenaDoAssistente cena, Guid id) =>
        await (await cena.Api.LerAsync($"{cena.Endereco}/{id}", cena.Token)).ConferirRecusaAsync(
            HttpStatusCode.NotFound, "Não encontrado", "Esta consulta não existe.");

    private static async Task<List<Guid>> TrechosDeAsync(CenaDoAssistente cena, Guid documentoId)
    {
        await using var escopo = cena.Api.Banco.Abrir(cena.Empresa.Id);
        return await escopo.Banco.TrechosDocumento.Where(t => t.DocumentoId == documentoId)
            .OrderBy(t => t.Ordem).Select(t => t.Id).ToListAsync(Cancelamento);
    }

    private static async Task<Guid> GravarAsync(
        CenaDoAssistente cena, Guid usuarioId, int dias = 0, params Guid[] trechos)
    {
        var consulta = new Consulta(
            cena.Equipe, usuarioId, "Pergunta?", "Resposta.", trechos, Exemplos.Agora.AddDays(dias));
        await cena.Api.Banco.GravarAsync(consulta);
        return consulta.Id;
    }
}
