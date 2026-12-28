using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Plataforma.Domain.Equipes;
using Plataforma.Infrastructure.Banco;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Relatorios;

public sealed class LerTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lista_so_os_da_equipe_do_mais_recente_para_o_mais_antigo_e_sem_o_texto()
    {
        var cena = await CenaDeRelatorios.CriarAsync(api);
        var outra = await cena.Empresa.EquipeAsync("Jurídico");
        var antigo = Exemplos.Relatorio(cena.Equipe, cena.Beatriz.Id);
        var novo = Exemplos.Relatorio(cena.Equipe, cena.Beatriz.Id, Exemplos.Agora.AddDays(1));
        await cena.GravarAsync(antigo, novo, Exemplos.Relatorio(outra, cena.Beatriz.Id));

        await (await api.LerAsync(cena.Endereco, cena.Token)).ConferirJsonAsync(
            $"[{Resumo(novo.Id, "2026-12-23")}, {Resumo(antigo.Id, "2026-12-22")}]");

        string Resumo(Guid id, string dia) => $$"""
            {
              "id": "{{id}}",
              "equipeId": "{{cena.Equipe}}",
              "equipeNome": "Compras",
              "tipo": "Periodo",
              "periodoInicio": "2026-12-22",
              "periodoFim": "2026-12-22",
              "geradoPor": { "id": "{{cena.Beatriz.Id}}", "nome": "Beatriz" },
              "criadoEm": "{{dia}}T12:00:00.000Z"
            }
            """;
    }

    [Fact]
    public async Task Relatorio_de_outra_equipe_ou_que_nao_existe_da_404()
    {
        var cena = await CenaDeRelatorios.CriarAsync(api);
        var outra = await cena.Empresa.EquipeAsync("Jurídico", (cena.Beatriz, PapelEquipe.Diretor));
        var alheio = Exemplos.Relatorio(outra, cena.Beatriz.Id);
        await cena.GravarAsync(alheio);

        foreach (var id in new[] { alheio.Id, Guid.NewGuid() })
        {
            await (await api.LerAsync($"{cena.Endereco}/{id}", cena.Token)).ConferirRecusaAsync(
                HttpStatusCode.NotFound, "Não encontrado", "Este relatório não existe.");
        }
    }

    [Fact]
    public async Task O_relatorio_guarda_os_numeros_de_quando_foi_gerado()
    {
        var cena = await CenaDeRelatorios.CriarAsync(api);
        var relatorio = Exemplos.Relatorio(cena.Equipe, cena.Beatriz.Id);
        await cena.GravarAsync(relatorio);

        var corpo = await (await api.LerAsync($"{cena.Endereco}/{relatorio.Id}", cena.Token)).LerCorpoAsync();

        Assert.Equal(
            """{"decisoesPropostas":1,"decisoesAprovadas":2,"decisoesAguardando":3,"acoes":4,"acoesConcluidas":5,"acoesAtrasadas":6,"documentosEnviados":7}""",
            corpo.GetProperty("numeros").GetRawText());
    }

    [Fact]
    public async Task Quantidade_de_consultas_ao_banco_nao_cresce_com_os_dados()
    {
        var cena = await CenaDeRelatorios.CriarAsync(api);
        var comandos = new ContadorDeComandos();
        await using var contada = api.Api.WithWebHostBuilder(b => b.ConfigureTestServices(
            s => s.ConfigureDbContext<PlataformaDbContext>(o => o.AddInterceptors(comandos))));
        using var cliente = contada.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", cena.Token);
        api.Api.Ia.NoLlm = _ => Task.FromResult(CenaDeRelatorios.Responder("A equipe tratou de compras. [1]"));
        await EncherAsync(1);
        // A primeira leitura também confere a sessão, que depois fica em memória.
        await MedirAsync(cena.Endereco);

        var (lista, detalhe, gerar) = await MedirTudoAsync();
        await EncherAsync(5);

        Assert.Equal((lista, detalhe, gerar), await MedirTudoAsync());
        // Uma de cada é a da política, que lê a equipe e o papel.
        Assert.Equal((1 + 1, 1 + 3), (lista, detalhe));

        async Task<(int, int, int)> MedirTudoAsync()
        {
            comandos.Total = 0;
            var gerado = await (await cliente.PostAsJsonAsync(
                cena.Endereco,
                new { periodoInicio = cena.Relogio.Hoje, periodoFim = cena.Relogio.Hoje },
                Cancelamento)).LerCorpoAsync(HttpStatusCode.Created);
            var daGeracao = comandos.Total;
            return (
                await MedirAsync(cena.Endereco),
                await MedirAsync($"{cena.Endereco}/{gerado.GetProperty("id").GetGuid()}"),
                daGeracao);
        }

        async Task<int> MedirAsync(string endereco)
        {
            comandos.Total = 0;
            await (await cliente.GetAsync(endereco, Cancelamento)).LerCorpoAsync();
            return comandos.Total;
        }

        async Task EncherAsync(int quantos)
        {
            for (var i = 0; i < quantos; i++)
            {
                var trechos = await cena.TrechosAsync("Norma", "Um.", "Dois.");
                await cena.GravarAsync(cena.Decisao("Decisão", fontes: trechos), cena.Acao("Ação"));
            }
        }
    }
}
