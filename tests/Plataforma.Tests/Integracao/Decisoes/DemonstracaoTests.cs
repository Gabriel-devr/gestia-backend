using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Plataforma.Application.Comum;
using Plataforma.Infrastructure.Seed;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Decisoes;

/// <summary>O que as telas mostram com os dados de demonstração. Nenhum teste daqui muda o banco.</summary>
public sealed class DemonstracaoTests(ApiDaDemonstracao api) : IClassFixture<ApiDaDemonstracao>
{
    private readonly IRelogio _relogio = api.Api.Services.GetRequiredService<IRelogio>();

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Minhas_acoes_tem_prazos_em_volta_de_hoje_em_duas_equipes()
    {
        var acoes = await ListarAsync("rafael.nunes", "/api/acoes/minhas");

        Assert.Equal(
            new[] { -4, -1, 1, 2, 17, 24 }.Select(d => $"{_relogio.Hoje.AddDays(d):yyyy-MM-dd}"),
            acoes.Select(a => a.GetProperty("prazo").GetString()));
        Assert.Equal(2, acoes.Select(a => a.GetProperty("equipeNome").GetString()).Distinct().Count());
    }

    [Fact]
    public async Task Minhas_decisoes_sao_quatro_com_uma_aguardando()
    {
        var minhas = await ListarAsync(
            "rafael.nunes",
            $"/api/equipes/{Ids.Equipe.Compras}/decisoes?propostaPorId={Ids.Pessoa.Rafael}");

        Assert.Equal(["AguardandoAprovacao", "Rejeitada", "Aprovada", "Aprovada"], minhas.Select(Status));
        Assert.Equal(
            ["Procedimento de Gestão de Contratos", "Política de Compras 2026"],
            minhas[0].GetProperty("fontes").EnumerateArray()
                .Select(f => f.GetProperty("documentoTitulo").GetString()));
        Assert.Equal(Ids.De(501), minhas[0].GetProperty("consultaOrigemId").GetGuid());
    }

    [Fact]
    public async Task Juridico_tem_dezessete_decisoes()
    {
        var decisoes = await ListarAsync(
            "marina.couto", $"/api/equipes/{Ids.Equipe.Juridico}/decisoes");

        Assert.Equal(
            [("AguardandoAprovacao", 3), ("Aprovada", 12), ("Rejeitada", 2)],
            decisoes.GroupBy(Status).Select(g => (g.Key, g.Count())).OrderBy(g => g.Key));
        Assert.Equal(
            decisoes.Select(d => d.GetProperty("criadoEm").GetString()).OrderDescending(),
            decisoes.Select(d => d.GetProperty("criadoEm").GetString()));
        Assert.All(decisoes, d => Assert.NotEqual(0, d.GetProperty("fontes").GetArrayLength()));
    }

    [Fact]
    public async Task Painel_do_Juridico_conta_o_que_esta_nas_listas()
    {
        var painel = await LerAsync("marina.couto", $"/api/equipes/{Ids.Equipe.Juridico}/painel");

        Assert.Equal(
            """{"decisoesPendentes":3,"acoesAtrasadas":2,"acoesEmAndamento":4,"documentosComErro":1}""",
            painel.GetProperty("totais").GetRawText());
        Assert.Equal(
            [Ids.De(613), Ids.De(612), Ids.De(611)], IdsDe(painel.GetProperty("decisoesPendentes")));
        Assert.Equal([Ids.De(721), Ids.De(722)], IdsDe(painel.GetProperty("acoesAtrasadas")));
        Assert.Equal(
            [Ids.De(721), Ids.De(723), Ids.De(725), Ids.De(726)],
            IdsDe(painel.GetProperty("acoesEmAndamento")));
        Assert.Equal([Ids.De(302)], IdsDe(painel.GetProperty("documentosComErro")));
    }

    /// <summary>Os números e o texto do seed, conferidos com uma conta feita no banco.</summary>
    [Fact]
    public async Task Juridico_tem_quatro_relatorios_com_os_numeros_do_banco()
    {
        var lista = await ListarAsync("marina.couto", $"/api/equipes/{Ids.Equipe.Juridico}/relatorios");

        Assert.Equal(4, lista.Count);
        Assert.Equal(
            lista.Select(r => r.GetProperty("criadoEm").GetString()).OrderDescending(),
            lista.Select(r => r.GetProperty("criadoEm").GetString()));
        var doMesPassado = lista.Single(r => r.GetProperty("id").GetGuid() == Ids.De(801));
        var mes = new DateOnly(_relogio.Hoje.Year, _relogio.Hoje.Month, 1);
        Assert.Equal($"{mes.AddMonths(-1):yyyy-MM-dd}", doMesPassado.GetProperty("periodoInicio").GetString());
        Assert.Equal($"{mes.AddDays(-1):yyyy-MM-dd}", doMesPassado.GetProperty("periodoFim").GetString());
        foreach (var resumo in lista)
        {
            var relatorio = await LerAsync(
                "marina.couto",
                $"/api/equipes/{Ids.Equipe.Juridico}/relatorios/{resumo.GetProperty("id").GetGuid()}");
            var texto = relatorio.GetProperty("conteudoMarkdown").GetString()!;
            Assert.StartsWith("## Decisões\n\nA equipe propôs ", texto);
            var fontes = relatorio.GetProperty("fontes").GetArrayLength();
            Assert.All(Enumerable.Range(1, fontes), n => Assert.Contains($"[{n}]", texto));
            Assert.DoesNotContain($"[{fontes + 1}]", texto);
            var periodo = _relogio.Periodo(
                resumo.GetProperty("periodoInicio").Deserialize<DateOnly>(),
                resumo.GetProperty("periodoFim").Deserialize<DateOnly>());
            Assert.Equal(
                await Contagens.LerAsync(
                    api.Banco, Ids.Equipe.Juridico, periodo.Inicio, periodo.Fim, _relogio.Hoje),
                relatorio.GetProperty("numeros").GetRawText());
        }
    }

    [Fact]
    public async Task Painel_do_Admin_bate_com_o_banco()
    {
        var painel = await LerAsync("helena.prado", "/api/empresa/painel");
        var mes = _relogio.MesAtual;
        await using var escopo = api.Banco.Abrir(Ids.Empresa.Aurora);
        var banco = escopo.Banco;

        // Os do mês dependem do dia em que o seed rodou.
        Assert.Equal(
            JsonSerializer.Serialize(new
            {
                usuarios = 42,
                equipes = 3,
                documentos = 60,
                documentosNoMes = await NoMesAsync(banco.Documentos.Select(d => d.CriadoEm)),
                consultasNoMes = await NoMesAsync(banco.Consultas.Select(c => c.CriadoEm)),
                decisoesNoMes = await NoMesAsync(banco.Decisoes.Select(d => d.CriadoEm)),
            }),
            painel.GetProperty("totais").GetRawText());
        Assert.Equal(
            new[] { Ids.De(302), Ids.De(314), Ids.De(321) },
            IdsDe(painel.GetProperty("documentosComErro")));

        async Task<int> NoMesAsync(IQueryable<DateTimeOffset> datas) =>
            (await datas.ToListAsync(Cancelamento)).Count(d => d >= mes.Inicio && d < mes.Fim);
    }

    [Fact]
    public async Task Colaborador_nao_ve_painel_nenhum()
    {
        foreach (var painel in new[] { $"equipes/{Ids.Equipe.Compras}", "empresa" })
        {
            var resposta = await api.LerAsync(
                $"/api/{painel}/painel", await api.TokenAsync("rafael.nunes"));
            Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        }
    }

    private static string Status(JsonElement item) => item.GetProperty("status").GetString()!;

    private static IEnumerable<Guid> IdsDe(JsonElement lista) =>
        lista.EnumerateArray().Select(i => i.GetProperty("id").GetGuid());

    private async Task<List<JsonElement>> ListarAsync(string pessoa, string endereco) =>
        [.. (await LerAsync(pessoa, endereco)).EnumerateArray()];

    private async Task<JsonElement> LerAsync(string pessoa, string endereco) =>
        await (await api.LerAsync(endereco, await api.TokenAsync(pessoa))).LerCorpoAsync();
}
