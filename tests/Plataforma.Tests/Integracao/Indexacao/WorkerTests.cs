using System.Net;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Indexacao;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Indexacao;

/// <summary>A indexação vista pela API, com o worker rodando dentro dela.</summary>
public sealed class WorkerTests(ApiDeIndexacao api) : IClassFixture<ApiDeIndexacao>, IAsyncLifetime
{
    private static readonly TimeSpan Paciencia = TimeSpan.FromSeconds(20);

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await api.ReiniciarAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Documento_enviado_passa_de_pendente_a_processando_e_a_indexado()
    {
        var empresa = await api.CriarEmpresaAsync();
        var diretor = await empresa.PessoaAsync("Beatriz");
        var equipe = await empresa.EquipeAsync("Compras", (diretor, PapelEquipe.Diretor));
        var endereco = $"/api/equipes/{equipe}/documentos";
        var token = (await api.AbrirSessaoAsync(diretor)).Token;
        var enviado = await EnviarAsync(PdfDeTeste.Curto());
        Assert.Equal("Pendente", enviado.GetProperty("statusIndexacao").GetString());
        var situacoes = new List<(string?, string?)>();
        api.Api.Ia.NoEmbedding = async (_, _) => situacoes.Add(await SituacaoAsync(enviado));

        await api.NovoWorker().ExecutarAsync(Cancelamento);

        Assert.Equal(("Processando", null), Assert.Single(situacoes));
        Assert.Equal(("Indexado", null), await SituacaoAsync(enviado));

        var corrompido = await EnviarAsync(ArquivoDeTeste.NovoPdf().Conteudo);
        await api.NovoWorker().ExecutarAsync(Cancelamento);
        Assert.Equal(
            ("Erro", "Não foi possível extrair o texto do arquivo."), await SituacaoAsync(corrompido));

        async Task<System.Text.Json.JsonElement> EnviarAsync(byte[] conteudo) =>
            await (await api.EnviarAsync(
                HttpMethod.Post, endereco,
                new ArquivoDeTeste("plano.pdf", ArquivoDeTeste.Pdf, conteudo).Formulario(),
                token: token)).LerCorpoAsync(HttpStatusCode.Accepted);

        async Task<(string?, string?)> SituacaoAsync(System.Text.Json.JsonElement documento)
        {
            var lista = await (await api.LerAsync(endereco, token)).LerCorpoAsync();
            var lido = lista.EnumerateArray().Single(
                d => d.GetProperty("id").GetGuid() == documento.GetProperty("id").GetGuid());
            return (
                lido.GetProperty("statusIndexacao").GetString(),
                lido.GetProperty("erroIndexacao").GetString());
        }
    }

    [Fact]
    public async Task Worker_avisa_do_modelo_errado_e_indexa_a_fila_sem_travar_a_api()
    {
        var primeiro = await api.EnfileirarAsync(idade: TimeSpan.FromMinutes(1));
        var segundo = await api.EnfileirarAsync();
        await using var comWorker = new ApiDeTeste(api.Banco) { ComWorker = true };
        CompartilharArquivos(comWorker);
        comWorker.Ia.ModelosComFalha = [
            new("modelo-de-embedding", MotivoDaIa.Configuracao, true),
            new("modelo-de-chat", MotivoDaIa.Configuracao, false),
        ];
        using var cliente = comWorker.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/health", Cancelamento)).StatusCode);

        await comWorker.Log.EsperarAsync("O modelo modelo-de-embedding do Gemini não respondeu bem: Configuracao. Enquanto isso durar, nenhum "
                + "documento novo é indexado e o assistente não responde.");
        await comWorker.Log.EsperarAsync(
            "O modelo modelo-de-chat do Gemini não respondeu bem: Configuracao. Enquanto isso durar, o "
                + "assistente não responde e os documentos são indexados sem perguntas sugeridas.");
        await comWorker.Log.EsperarAsync($"Documento {segundo.Id} indexado.");
        await primeiro.ConferirAsync(StatusIndexacao.Indexado, 1);
    }

    [Fact]
    public async Task Parar_a_api_no_meio_devolve_o_documento_a_fila()
    {
        var item = await api.EnfileirarAsync();
        var comecou = new TaskCompletionSource();
        await using (var comWorker = new ApiDeTeste(api.Banco) { ComWorker = true })
        {
            CompartilharArquivos(comWorker);
            comWorker.Ia.NoEmbedding = async (_, cancelamento) =>
            {
                comecou.SetResult();
                await Task.Delay(Timeout.Infinite, cancelamento);
            };
            comWorker.CreateClient().Dispose();
            await comecou.Task.WaitAsync(Paciencia, Cancelamento);
        }

        await item.ConferirAsync(StatusIndexacao.Pendente, 0, TimeSpan.Zero);
    }

    [Fact]
    public async Task Worker_apaga_so_os_tokens_vencidos_ha_mais_de_sete_dias()
    {
        var pessoa = await api.CriarPessoaAsync();
        var agora = api.Relogio.GetUtcNow();
        var (velho, recente, aberto) = (Token(-8), Token(-6), Token(1));
        await api.Banco.GravarAsync(velho, recente, aberto);
        await using var comWorker = new ApiDeTeste(api.Banco) { ComWorker = true };
        comWorker.CreateClient().Dispose();

        await comWorker.Log.EsperarAsync("Tokens de renovação vencidos apagados: 1.");

        await using var escopo = api.Banco.Abrir(pessoa.OrganizacaoId);
        Assert.Equal(
            new[] { recente.Id, aberto.Id }.Order(),
            (await escopo.Banco.RefreshTokens.Where(t => t.UsuarioId == pessoa.Id)
                .Select(t => t.Id).ToListAsync(Cancelamento)).Order());

        RefreshToken Token(int venceEm) => new(
            pessoa.Id, Guid.NewGuid(), Exemplos.HashNovo(), agora.AddDays(-20), agora.AddDays(venceEm));
    }

    private void CompartilharArquivos(ApiDeTeste outra)
    {
        foreach (var (caminho, arquivo) in api.Api.Armazenamento.Arquivos)
        {
            outra.Armazenamento.Arquivos[caminho] = arquivo;
        }
    }
}
