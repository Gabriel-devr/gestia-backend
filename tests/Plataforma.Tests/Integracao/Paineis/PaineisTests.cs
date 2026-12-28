using System.Data.Common;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Plataforma.Application.Comum;
using Plataforma.Domain.Acoes;
using Plataforma.Domain.Consultas;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;
using Plataforma.Infrastructure.Banco;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Paineis;

public sealed class PaineisTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    private DateOnly Hoje => api.Api.Services.GetRequiredService<IRelogio>().Hoje;

    [Fact]
    public async Task Painel_da_equipe_traz_o_que_esta_parado()
    {
        var cena = await CriarCenaAsync();
        var (beatriz, rafael) = (cena.Beatriz.Id, cena.Rafael.Id);
        var aprovada = Exemplos.Decisao(cena.Equipe, rafael, "Aprovada");
        aprovada.Aprovar(beatriz, null, Exemplos.Agora);
        var outra = await cena.Empresa.EquipeAsync("Jurídico");
        await GravarAsync(
            cena,
            Exemplos.Decisao(cena.Equipe, rafael, "Nova", Exemplos.Agora.AddDays(1)),
            Exemplos.Decisao(cena.Equipe, beatriz, "Antiga"),
            aprovada,
            Exemplos.Decisao(outra, rafael, "De outra equipe"),
            Acao("Hoje", 0),
            Acao("Ontem", -1),
            Acao("Atrasada em andamento", -3, StatusAcao.EmAndamento),
            Acao("Em andamento", 5, StatusAcao.EmAndamento),
            Acao("Concluída", -2, StatusAcao.Concluida),
            Acao("Cancelada", -2, StatusAcao.Cancelada),
            Exemplos.Acao(outra, rafael, beatriz, "De outra equipe", Hoje.AddDays(-1)));
        await ComErroAsync(cena, cena.Equipe, "Erro antigo", 0);
        await ComErroAsync(cena, cena.Equipe, "Erro novo", 1);
        await ComErroAsync(cena, cena.Equipe, "Erro revogado", 2, d => d.Revogar());
        await ComErroAsync(cena, outra, "De outra equipe", 0);
        await cena.Empresa.DocumentoAsync(cena.Equipe, cena.Beatriz, "Na fila");

        var painel = await (await api.LerAsync(cena.Endereco, cena.Token)).LerCorpoAsync();

        Assert.Equal(
            [
                "equipeId", "equipeNome", "totais", "decisoesPendentes", "acoesAtrasadas",
                "acoesEmAndamento", "documentosComErro",
            ],
            painel.EnumerateObject().Select(p => p.Name));
        Assert.Equal(cena.Equipe, painel.GetProperty("equipeId").GetGuid());
        Assert.Equal("Compras", painel.GetProperty("equipeNome").GetString());
        Assert.Equal(
            """{"decisoesPendentes":2,"acoesAtrasadas":2,"acoesEmAndamento":2,"documentosComErro":2}""",
            painel.GetProperty("totais").GetRawText());
        Assert.Equal(["Antiga", "Nova"], Titulos(painel, "decisoesPendentes"));
        Assert.Equal(["Atrasada em andamento", "Ontem"], Titulos(painel, "acoesAtrasadas"));
        Assert.Equal(["Atrasada em andamento", "Em andamento"], Titulos(painel, "acoesEmAndamento"));
        Assert.Equal(["Erro novo", "Erro antigo"], Titulos(painel, "documentosComErro"));
        // Os itens são os mesmos das listas de cada tela.
        await ConferirItemAsync("decisoesPendentes", "decisoes");
        await ConferirItemAsync("acoesAtrasadas", "acoes");
        await ConferirItemAsync("documentosComErro", "documentos");

        Acao Acao(string titulo, int dias, StatusAcao status = StatusAcao.Aberta)
        {
            var acao = Exemplos.Acao(cena.Equipe, rafael, beatriz, titulo, Hoje.AddDays(dias));
            acao.MudarStatus(status, Exemplos.Agora);
            return acao;
        }

        async Task ConferirItemAsync(string campo, string lista)
        {
            var item = painel.GetProperty(campo)[0];
            var todos = await (await api.LerAsync($"/api/equipes/{cena.Equipe}/{lista}", cena.Token))
                .LerCorpoAsync();
            Assert.Contains(item.GetRawText(), todos.EnumerateArray().Select(i => i.GetRawText()));
        }
    }

    [Fact]
    public async Task Equipe_sem_pendencia_tem_listas_vazias()
    {
        var cena = await CriarCenaAsync();

        await (await api.LerAsync(cena.Endereco, cena.Token)).ConferirJsonAsync($$"""
            {
              "equipeId": "{{cena.Equipe}}",
              "equipeNome": "Compras",
              "totais": {
                "decisoesPendentes": 0,
                "acoesAtrasadas": 0,
                "acoesEmAndamento": 0,
                "documentosComErro": 0
              },
              "decisoesPendentes": [],
              "acoesAtrasadas": [],
              "acoesEmAndamento": [],
              "documentosComErro": []
            }
            """);
    }

    /// <summary>Às 22:30 de São Paulo já é o dia seguinte em UTC.</summary>
    [Fact]
    public async Task O_dia_vira_a_meia_noite_do_fuso_e_nao_de_UTC()
    {
        var cena = await CriarCenaAsync();
        await using var propria = new ApiDeTeste(api.Banco, ("Fuso", "America/Sao_Paulo"));
        var agora = propria.Relogio.GetUtcNow();
        var alvo = new DateTimeOffset(agora.Year, agora.Month, agora.Day, 1, 30, 0, TimeSpan.Zero).AddDays(2);
        propria.Relogio.Adiantar(alvo - agora);
        var hoje = DateOnly.FromDateTime(alvo.UtcDateTime).AddDays(-1);
        using var cliente = ApiComBanco.ClienteDe(propria);
        string? token = null;
        token = (await SessaoDeTeste.LerAsync(await EnviarAsync(
            HttpMethod.Post, "/api/auth/login",
            new { email = cena.Beatriz.Email, senha = ApiComBanco.Senha }))).Token;

        var acoes = $"/api/equipes/{cena.Equipe}/acoes";
        await (await CriarAsync("De hoje", hoje)).LerCorpoAsync(HttpStatusCode.Created);
        await (await CriarAsync("De ontem", hoje.AddDays(-1)))
            .ConferirCamposAsync(("prazo", "O prazo não pode estar no passado."));
        Assert.Empty(await AtrasadasAsync());
        // Uma hora e meia depois, o dia acaba também em São Paulo.
        propria.Relogio.Adiantar(TimeSpan.FromMinutes(91));
        Assert.Equal(["De hoje"], await AtrasadasAsync());

        async Task<IEnumerable<string?>> AtrasadasAsync() => Titulos(
            await (await EnviarAsync(HttpMethod.Get, cena.Endereco)).LerCorpoAsync(), "acoesAtrasadas");

        Task<HttpResponseMessage> CriarAsync(string titulo, DateOnly prazo) => EnviarAsync(
            HttpMethod.Post, acoes, new { titulo, responsavelId = cena.Rafael.Id, prazo });

        async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string endereco, object? corpo = null)
        {
            using var pedido = new HttpRequestMessage(metodo, endereco);
            pedido.Content = corpo is null ? null : System.Net.Http.Json.JsonContent.Create(corpo);
            pedido.Headers.Authorization = new("Bearer", token);
            return await cliente.SendAsync(pedido, Cancelamento);
        }
    }

    [Fact]
    public async Task Painel_da_empresa_conta_so_o_que_e_dela_e_o_mes_do_fuso()
    {
        var cena = await CriarCenaAsync();
        await cena.Empresa.PessoaAsync("Desativada", ativa: false);
        var outra = await cena.Empresa.EquipeAsync("Jurídico");
        var mes = api.Api.Services.GetRequiredService<IRelogio>().MesAtual;
        // O primeiro e o último instante do mês, e os vizinhos de fora.
        DateTimeOffset[] datas =
        [
            mes.Inicio.AddSeconds(-1), mes.Inicio, mes.Fim.AddSeconds(-1), mes.Fim,
        ];
        foreach (var em in datas)
        {
            await cena.Empresa.DocumentoAsync(outra, cena.Beatriz, em: em);
            await GravarAsync(
                cena,
                Exemplos.Decisao(cena.Equipe, cena.Rafael.Id, em: em),
                new Consulta(outra, cena.Rafael.Id, "Pergunta?", "Resposta.", [], em));
        }

        var antigo = await ComErroAsync(cena, cena.Equipe, "Erro antigo", 0, em: mes.Inicio.AddDays(-60));
        var novo = await ComErroAsync(cena, outra, "Erro novo", 0, em: mes.Inicio.AddDays(-50));
        await ComErroAsync(
            cena, outra, "Erro revogado", 0, d => d.Revogar(), mes.Inicio.AddDays(-40));
        var deFora = await CriarCenaAsync();
        await ComErroAsync(deFora, deFora.Equipe, "De outra empresa", 0);
        await GravarAsync(deFora, Exemplos.Decisao(deFora.Equipe, deFora.Rafael.Id, em: mes.Inicio));

        var painel = await (await api.LerAsync(
            "/api/empresa/painel", (await api.AbrirSessaoAsync(cena.Empresa.Admin)).Token)).LerCorpoAsync();

        Assert.Equal(["totais", "documentosComErro"], painel.EnumerateObject().Select(p => p.Name));
        // Admin, Beatriz, Rafael e a desativada. O documento revogado ainda é um documento.
        Assert.Equal(
            """
            {"usuarios":4,"equipes":2,"documentos":7,"documentosNoMes":2,"consultasNoMes":2,"decisoesNoMes":2}
            """,
            painel.GetProperty("totais").GetRawText());
        Assert.Equal(
            [novo, antigo],
            painel.GetProperty("documentosComErro").EnumerateArray()
                .Select(d => d.GetProperty("id").GetGuid()));
        Assert.Equal(
            "Jurídico",
            painel.GetProperty("documentosComErro")[0].GetProperty("equipeNome").GetString());
    }

    [Fact]
    public async Task Quantidade_de_consultas_ao_banco_nao_cresce_com_os_dados()
    {
        var cena = await CriarCenaAsync();
        var comandos = new ContadorDeComandos();
        await using var contada = api.Api.WithWebHostBuilder(b => b.ConfigureTestServices(
            s => s.ConfigureDbContext<PlataformaDbContext>(o => o.AddInterceptors(comandos))));
        using var cliente = contada.CreateClient();
        var admin = (await api.AbrirSessaoAsync(cena.Empresa.Admin)).Token;
        await EncherAsync(1);
        // A primeira leitura também confere a sessão, que depois fica em memória.
        await MedirAsync(cena.Endereco, cena.Token);
        await MedirAsync("/api/empresa/painel", admin);

        var (equipe, empresa) =
            (await MedirAsync(cena.Endereco, cena.Token), await MedirAsync("/api/empresa/painel", admin));
        await EncherAsync(4);

        // A primeira é a da política, que lê a equipe e o papel.
        Assert.Equal(1 + 5, equipe);
        Assert.Equal(2, empresa);
        Assert.Equal(equipe, await MedirAsync(cena.Endereco, cena.Token));
        Assert.Equal(empresa, await MedirAsync("/api/empresa/painel", admin));

        async Task EncherAsync(int quantos)
        {
            for (var i = 0; i < quantos; i++)
            {
                TrechoDocumento? trecho = null;
                var documento = await cena.Empresa.DocumentoAsync(cena.Equipe, cena.Beatriz);
                await api.MudarComoAsync(cena.Empresa.Id, async banco =>
                {
                    var lido = await banco.Documentos.SingleAsync(d => d.Id == documento.Id, Cancelamento);
                    lido.ConcluirIndexacao(1, Exemplos.Agora);
                    banco.TrechosDocumento.Add(
                        trecho = new(lido, 1, 1, null, "Texto.", false, Exemplos.Agora));
                });
                var andamento = Exemplos.Acao(cena.Equipe, cena.Rafael.Id, cena.Beatriz.Id);
                andamento.MudarStatus(StatusAcao.EmAndamento, Exemplos.Agora);
                await GravarAsync(
                    cena, andamento, Exemplos.Decisao(cena.Equipe, cena.Rafael.Id, fontes: trecho!));
                await ComErroAsync(cena, cena.Equipe, "Erro", i);
            }
        }

        async Task<int> MedirAsync(string endereco, string token)
        {
            comandos.Total = 0;
            using var pedido = new HttpRequestMessage(HttpMethod.Get, endereco);
            pedido.Headers.Authorization = new("Bearer", token);
            await (await cliente.SendAsync(pedido, Cancelamento)).LerCorpoAsync();
            return comandos.Total;
        }
    }

    private static IEnumerable<string?> Titulos(JsonElement painel, string campo) =>
        painel.GetProperty(campo).EnumerateArray().Select(i => i.GetProperty("titulo").GetString());

    private async Task<Cena> CriarCenaAsync()
    {
        var empresa = await api.CriarEmpresaAsync();
        var beatriz = await empresa.PessoaAsync("Beatriz");
        var rafael = await empresa.PessoaAsync("Rafael");
        var equipe = await empresa.EquipeAsync(
            "Compras", (beatriz, PapelEquipe.Diretor), (rafael, PapelEquipe.Colaborador));
        return new(empresa, beatriz, rafael, equipe, (await api.AbrirSessaoAsync(beatriz)).Token);
    }

    private Task GravarAsync(Cena cena, params object[] entidades) =>
        api.Banco.GravarComEmpresaAsync(cena.Empresa.Id, entidades);

    private async Task<Guid> ComErroAsync(
        Cena cena, Guid equipe, string titulo, int dias, Action<Documento>? mudar = null,
        DateTimeOffset? em = null)
    {
        var documento = await cena.Empresa.DocumentoAsync(
            equipe, cena.Beatriz, titulo, em ?? Exemplos.Agora.AddDays(dias));
        await api.MudarComoAsync(cena.Empresa.Id, async banco =>
        {
            var lido = await banco.Documentos.SingleAsync(d => d.Id == documento.Id, Cancelamento);
            lido.RecusarIndexacao("Sem texto.");
            mudar?.Invoke(lido);
        });
        return documento.Id;
    }

    /// <param name="Token">Da Beatriz, que dirige a equipe.</param>
    private sealed record Cena(
        EmpresaDeTeste Empresa, Usuario Beatriz, Usuario Rafael, Guid Equipe, string Token)
    {
        public string Endereco => $"/api/equipes/{Equipe}/painel";
    }

    private sealed class ContadorDeComandos : DbCommandInterceptor
    {
        public int Total { get; set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Total++;
            return ValueTask.FromResult(result);
        }
    }
}
