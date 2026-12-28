using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Domain.Auditoria;
using Plataforma.Domain.Consultas;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;
using Plataforma.Infrastructure.Banco;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Empresas;

public sealed class EmpresasTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private const string Lista = "/api/plataforma/empresas";

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Empresa_traz_so_o_cadastro_e_os_contadores_dela()
    {
        var empresa = await api.CriarEmpresaAsync();
        var beatriz = await empresa.PessoaAsync("Beatriz");
        await empresa.PessoaAsync("Desativada", ativa: false);
        var compras = await empresa.EquipeAsync("Compras", (beatriz, PapelEquipe.Diretor));
        var juridico = await empresa.EquipeAsync("Jurídico");
        await empresa.DocumentoAsync(compras, beatriz);
        var revogado = await empresa.DocumentoAsync(juridico, beatriz);
        await api.MudarComoAsync(empresa.Id, async b =>
            (await b.Documentos.SingleAsync(d => d.Id == revogado.Id, Cancelamento)).Revogar());
        // O primeiro e o último instante do mês no fuso da API, e os vizinhos de fora.
        var mes = api.Api.Services.GetRequiredService<IRelogio>().MesAtual;
        await api.Banco.GravarComEmpresaAsync(
            empresa.Id,
            Pergunta(compras, beatriz, mes.Inicio.AddSeconds(-1)),
            Pergunta(compras, beatriz, mes.Inicio),
            Pergunta(juridico, beatriz, mes.Fim.AddSeconds(-1)),
            Pergunta(juridico, beatriz, mes.Fim));
        var outra = await api.CriarEmpresaAsync();
        var deFora = await outra.PessoaAsync("De fora");
        var equipeDeFora = await outra.EquipeAsync("Compras");
        await api.Banco.GravarComEmpresaAsync(
            outra.Id, Pergunta(equipeDeFora, deFora, mes.Inicio));

        var token = await SuperAdminAsync();
        var daLista = (await (await api.LerAsync(Lista, token)).LerCorpoAsync()).EnumerateArray()
            .ToDictionary(e => e.GetProperty("id").GetGuid());
        var alterada = await AlterarAsync(empresa.Id, "Ativa", token);

        await alterada.ConferirJsonAsync(daLista[empresa.Id].GetRawText());
        var cnpj = await CnpjAsync(empresa.Id);
        await alterada.ConferirJsonAsync($$"""
            {
              "id": "{{empresa.Id}}",
              "nome": "Empresa",
              "cnpj": "{{cnpj[..2]}}.{{cnpj[2..5]}}.{{cnpj[5..8]}}/{{cnpj[8..12]}}-{{cnpj[12..]}}",
              "status": "Ativa",
              "criadoEm": "2026-12-22T12:00:00.000Z",
              "totalUsuarios": 3,
              "totalDocumentos": 2,
              "consultasNoMes": 2
            }
            """);
        Assert.Equal((2, 0, 1), Contadores(daLista[outra.Id]));
    }

    [Fact]
    public async Task So_o_SuperAdmin_entra_na_plataforma()
    {
        var empresa = await api.CriarEmpresaAsync();
        var diretor = await empresa.PessoaAsync("Diretor");
        var colaborador = await empresa.PessoaAsync("Colaborador");
        await empresa.EquipeAsync(
            "Compras", (diretor, PapelEquipe.Diretor), (colaborador, PapelEquipe.Colaborador));

        foreach (var pessoa in new[] { empresa.Admin, diretor, colaborador })
        {
            var token = (await api.AbrirSessaoAsync(pessoa)).Token;
            foreach (var resposta in new[]
            {
                await api.LerAsync(Lista, token), await AlterarAsync(empresa.Id, "Suspensa", token),
            })
            {
                await resposta.ConferirRecusaAsync(
                    HttpStatusCode.Forbidden, "Sem permissão", "Seu papel não permite esta ação.");
            }

            // O 403 não mudou nada: a sessão segue valendo.
            Assert.Equal(HttpStatusCode.OK, await LerEuAsync(token));
        }

        await ConferirSemSessaoAsync(await api.LerAsync(Lista, token: null));
        await ConferirSemSessaoAsync(await AlterarAsync(empresa.Id, "Suspensa", token: null));
    }

    [Fact]
    public async Task Empresa_que_nao_existe_da_404_antes_de_olhar_o_status()
    {
        var token = await SuperAdminAsync();

        await (await AlterarAsync(Guid.NewGuid(), "Qualquer", token)).ConferirRecusaAsync(
            HttpStatusCode.NotFound, "Não encontrado", "Esta empresa não existe.");
        await (await api.EnviarAsync(
                HttpMethod.Patch, $"{Lista}/aurora/status", new { status = "Ativa" }, token: token))
            .ConferirRecusaAsync(HttpStatusCode.NotFound, "Não encontrado", "Este endereço não existe.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{}")]
    [InlineData("""{ "status": null }""")]
    [InlineData("""{ "status": "" }""")]
    [InlineData("""{ "status": "suspensa" }""")]
    [InlineData("""{ "status": "1" }""")]
    public async Task Status_que_nao_existe_e_recusado(string? corpo)
    {
        var empresa = await api.CriarEmpresaAsync();

        var resposta = await api.EnviarAsync(
            HttpMethod.Patch,
            $"{Lista}/{empresa.Id}/status",
            corpo is null ? null : new StringContent(corpo, null, "application/json"),
            token: await SuperAdminAsync());

        await resposta.ConferirCamposAsync(("status", "Status inválido."));
    }

    [Fact]
    public async Task Suspender_derruba_na_hora_quem_esta_dentro_e_reativar_devolve_o_acesso()
    {
        var empresa = await api.CriarEmpresaAsync();
        var colaborador = await empresa.PessoaAsync("Colaborador");
        var sessoes = new[]
        {
            await api.AbrirSessaoAsync(empresa.Admin), await api.AbrirSessaoAsync(colaborador),
        };
        var deFora = await api.AbrirSessaoAsync((await api.CriarEmpresaAsync()).Admin);
        // Guarda as sessões na memória da API: a suspensão precisa valer mesmo assim.
        foreach (var sessao in sessoes.Append(deFora))
        {
            Assert.Equal(HttpStatusCode.OK, await LerEuAsync(sessao.Token));
        }

        var token = await SuperAdminAsync();
        await ConferirStatusAsync("Suspensa", await AlterarAsync(empresa.Id, "Suspensa", token));

        foreach (var sessao in sessoes)
        {
            await ConferirSemSessaoAsync(await api.LerAsync("/api/me", sessao.Token));
            await ConferirSemSessaoAsync(await api.RenovarAsync(sessao.Cookie));
        }

        await ConferirSuspensaAsync(await api.EntrarAsync(colaborador.Email));
        Assert.Equal(HttpStatusCode.OK, await LerEuAsync(deFora.Token));

        await ConferirStatusAsync("Ativa", await AlterarAsync(empresa.Id, "Ativa", token));

        foreach (var sessao in sessoes)
        {
            Assert.Equal(HttpStatusCode.OK, await LerEuAsync(sessao.Token));
            // A recusa não gastou o token de renovação.
            var renovada = await SessaoDeTeste.LerAsync(await api.RenovarAsync(sessao.Cookie));
            Assert.Equal(HttpStatusCode.OK, await LerEuAsync(renovada.Token));
        }

        await api.AbrirSessaoAsync(colaborador);
    }

    [Fact]
    public async Task Entrar_ou_renovar_a_espera_da_conta_ve_a_suspensao_que_chegou_antes()
    {
        var empresa = await api.CriarEmpresaAsync();
        var sessao = await api.AbrirSessaoAsync(empresa.Admin);
        var token = await SuperAdminAsync();
        await using var trava = api.Banco.Abrir();
        var processo = await trava.FixarConexaoAsync();
        await using var transacao = await trava.Banco.Database.BeginTransactionAsync(Cancelamento);
        await trava.Banco.TravarUsuarioAsync(empresa.Admin.Id, TravaDeUsuario.Exclusiva, Cancelamento);

        var entrada = api.EntrarAsync(empresa.Admin.Email);
        var renovacao = api.RenovarAsync(sessao.Cookie);
        await api.Banco.EsperarParadosPorAsync(processo, 2);
        await ConferirStatusAsync("Suspensa", await AlterarAsync(empresa.Id, "Suspensa", token));
        await transacao.CommitAsync(Cancelamento);

        await ConferirSuspensaAsync(await entrada);
        await ConferirSemSessaoAsync(await renovacao);
        await AlterarAsync(empresa.Id, "Ativa", token);
        Assert.Equal(HttpStatusCode.OK, (await api.RenovarAsync(sessao.Cookie)).StatusCode);
    }

    /// <summary>O pior caso: a empresa já foi conferida, e a suspensão chega antes de a sessão ser gravada.</summary>
    [Fact]
    public async Task Sessao_aberta_no_meio_da_suspensao_ja_nasce_recusada()
    {
        var empresa = await api.CriarEmpresaAsync();
        var token = await SuperAdminAsync();
        var pausa = new PausaAoAbrirSessao();
        await using var pausada = api.Api.WithWebHostBuilder(b => b.ConfigureTestServices(
            s => s.ConfigureDbContext<PlataformaDbContext>(o => o.AddInterceptors(pausa))));
        using var cliente = pausada.CreateClient(new() { HandleCookies = false });

        var entrada = EnviarAsync(
            HttpMethod.Post, "/api/auth/login",
            new { email = empresa.Admin.Email, senha = ApiComBanco.Senha });
        await pausa.Chegou.Task.WaitAsync(TimeSpan.FromSeconds(10), Cancelamento);
        await ConferirStatusAsync("Suspensa", await MudarAsync("Suspensa"));
        pausa.Seguir.SetResult();
        var sessao = await SessaoDeTeste.LerAsync(await entrada);

        await ConferirSemSessaoAsync(
            await EnviarAsync(HttpMethod.Get, "/api/me", acesso: sessao.Token));
        await ConferirSemSessaoAsync(await api.RenovarAsync(sessao.Cookie));

        await MudarAsync("Ativa");
        Assert.Equal(
            HttpStatusCode.OK,
            (await EnviarAsync(HttpMethod.Get, "/api/me", acesso: sessao.Token)).StatusCode);

        Task<HttpResponseMessage> MudarAsync(string status) => EnviarAsync(
            HttpMethod.Patch, $"{Lista}/{empresa.Id}/status", new { status }, token);

        async Task<HttpResponseMessage> EnviarAsync(
            HttpMethod metodo, string endereco, object? corpo = null, string? acesso = null)
        {
            using var pedido = new HttpRequestMessage(metodo, endereco);
            pedido.Content = corpo is null ? null : System.Net.Http.Json.JsonContent.Create(corpo);
            pedido.Headers.Authorization = acesso is null ? null : new("Bearer", acesso);
            return await cliente.SendAsync(pedido, Cancelamento);
        }
    }

    [Fact]
    public async Task Suspensao_gravada_vale_mesmo_se_a_conexao_cair_na_confirmacao()
    {
        var empresa = await api.CriarEmpresaAsync();
        var sessao = await api.AbrirSessaoAsync(empresa.Admin);
        Assert.Equal(HttpStatusCode.OK, await LerEuAsync(sessao.Token));
        var token = await SuperAdminAsync();
        Assert.Equal(HttpStatusCode.OK, await LerEuAsync(token));

        api.Api.Commit.Quando = FalhaNoCommit.Momento.Depois;
        var resposta = await AlterarAsync(empresa.Id, "Suspensa", token);

        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        await ConferirSemSessaoAsync(await api.LerAsync("/api/me", sessao.Token));
    }

    [Fact]
    public async Task Mudanca_de_status_fica_na_auditoria_da_empresa_com_o_autor()
    {
        var empresa = await api.CriarEmpresaAsync();
        var carlos = await api.CriarPessoaAsync(PapelSistema.SuperAdmin);
        var token = (await api.AbrirSessaoAsync(carlos)).Token;

        await AlterarAsync(empresa.Id, "Suspensa", token);
        // Repetir não muda nada, e por isso não deixa registro.
        await ConferirStatusAsync("Suspensa", await AlterarAsync(empresa.Id, "Suspensa", token));

        await using var escopo = api.Banco.Abrir(empresa.Id);
        var registro = await escopo.Banco.LogsAuditoria.AsNoTracking()
            .SingleAsync(r => r.Acao == AcaoAuditoria.Alterou, Cancelamento);
        Assert.Equal(
            ("Organizacao", empresa.Id, carlos.Id),
            (registro.Entidade, registro.EntidadeId, registro.UsuarioId));
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""{ "status": { "antes": "Ativa", "depois": "Suspensa" } }"""),
                JsonNode.Parse(registro.Dados)),
            registro.Dados);
    }

    [Fact]
    public async Task Lista_sai_em_uma_consulta_so()
    {
        var token = await SuperAdminAsync();
        var comandos = new ContadorDeComandos();
        await using var contada = api.Api.WithWebHostBuilder(b => b.ConfigureTestServices(
            s => s.ConfigureDbContext<PlataformaDbContext>(o => o.AddInterceptors(comandos))));
        using var cliente = contada.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", token);
        await api.CriarEmpresaAsync();
        // A primeira leitura também confere a sessão, que depois fica em memória.
        await MedirAsync();

        var antes = await MedirAsync();
        await api.CriarEmpresaAsync();

        Assert.Equal(1, antes);
        Assert.Equal(1, await MedirAsync());

        async Task<int> MedirAsync()
        {
            comandos.Total = 0;
            await (await cliente.GetAsync(Lista, Cancelamento)).LerCorpoAsync();
            return comandos.Total;
        }
    }

    private static Consulta Pergunta(Guid equipe, Usuario pessoa, DateTimeOffset em) =>
        new(equipe, pessoa.Id, "Pergunta?", "Resposta.", [], em);

    private static (int, int, int) Contadores(JsonElement empresa) => (
        empresa.GetProperty("totalUsuarios").GetInt32(),
        empresa.GetProperty("totalDocumentos").GetInt32(),
        empresa.GetProperty("consultasNoMes").GetInt32());

    private async Task<string> SuperAdminAsync() =>
        (await api.AbrirSessaoAsync(await api.CriarPessoaAsync(PapelSistema.SuperAdmin))).Token;

    private Task<HttpResponseMessage> AlterarAsync(Guid empresa, string status, string? token) =>
        api.EnviarAsync(HttpMethod.Patch, $"{Lista}/{empresa}/status", new { status }, token: token);

    private async Task<HttpStatusCode> LerEuAsync(string token) =>
        (await api.LerAsync("/api/me", token)).StatusCode;

    private async Task<string> CnpjAsync(Guid empresa)
    {
        await using var escopo = api.Banco.Abrir(empresa);
        return await escopo.Banco.Organizacoes.Select(o => o.Cnpj).SingleAsync(Cancelamento);
    }

    private static async Task ConferirStatusAsync(string esperado, HttpResponseMessage resposta) =>
        Assert.Equal(esperado, (await resposta.LerCorpoAsync()).GetProperty("status").GetString());

    private static Task ConferirSemSessaoAsync(HttpResponseMessage resposta) =>
        resposta.ConferirRecusaAsync(
            HttpStatusCode.Unauthorized, "Não autenticado", "Entre de novo para continuar.");

    private static Task ConferirSuspensaAsync(HttpResponseMessage resposta) =>
        resposta.ConferirProblemaAsync(HttpStatusCode.Forbidden, """
            {
              "status": 403,
              "title": "Sem permissão",
              "detail": "O acesso da sua empresa está suspenso.",
              "codigo": "empresa_suspensa"
            }
            """);

    /// <summary>Segura o primeiro login entre a conferência da empresa e a gravação da sessão.</summary>
    private sealed class PausaAoAbrirSessao : SaveChangesInterceptor
    {
        public TaskCompletionSource Chegou { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Seguir { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<RefreshToken>().Any() && Chegou.TrySetResult())
            {
                await Seguir.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            }

            return result;
        }
    }
}
