using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Plataforma.Application.Documentos;
using Plataforma.Infrastructure;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Documentos;

/// <summary>O cliente do Supabase Storage contra um servidor HTTP local que imita as respostas.</summary>
public sealed class SupabaseStorageTests : IAsyncLifetime
{
    private const string Chave = "chave-sigilosa";
    private const string Token = "token-sigiloso";
    private const string Caminho = "org/a/equipe/b/c.pdf";
    private const string LinkAssinado =
        $$"""{ "signedURL": "/object/sign/documentos/{{Caminho}}?token={{Token}}" }""";

    private const string NaoAchou =
        """{ "statusCode": "404", "error": "not_found", "message": "Object not found" }""";

    private static readonly TimeSpan Validade = TimeSpan.FromMinutes(5);

    private readonly LogEmMemoria _log = new();
    private readonly ServidorHttpLocal _servidor = new();
    private ServiceProvider? _servicos;

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    private IArmazenamento Armazenamento => _servicos!.GetRequiredService<IArmazenamento>();

    private string Raiz => $"{_servidor.Url}/storage/v1";

    public async ValueTask InitializeAsync()
    {
        await _servidor.IniciarAsync();
        _servicos = Conectar(_servidor.Url);
    }

    public async ValueTask DisposeAsync()
    {
        await _servicos!.DisposeAsync();
        await _servidor.DisposeAsync();
    }

    [Fact]
    public async Task Envia_o_conteudo_com_o_tipo_e_a_chave()
    {
        await Armazenamento.EnviarAsync(Caminho, "application/pdf", Conteudo("%PDF-"), Cancelamento);

        Assert.Equal(
            new ServidorHttpLocal.Pedido(
                $"POST /storage/v1/object/documentos/{Caminho}", Chave, "application/pdf", "%PDF-"),
            Assert.Single(_servidor.Pedidos));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("Preços & prazos #1?.docx", "&download=Pre%C3%A7os%20%26%20prazos%20%231%3F.docx")]
    [InlineData("a\r\nb\"/../c.docx", "&download=a%0D%0Ab%22%2F..%2Fc.docx")]
    public async Task Link_vira_endereco_completo_com_o_nome_codificado(string? nome, string sufixo)
    {
        Responder(200, LinkAssinado);

        var link = await Armazenamento.CriarLinkAsync(Caminho, Validade, nome, Cancelamento);

        Assert.Equal(
            $"{Raiz}/object/sign/documentos/{Caminho}?token={Token}{sufixo}", link!.OriginalString);
        var pedido = Assert.Single(_servidor.Pedidos);
        Assert.Equal($"POST /storage/v1/object/sign/documentos/{Caminho}", pedido.Destino);
        Assert.Equal("""{"expiresIn":300}""", pedido.Corpo);
    }

    [Theory]
    [InlineData($$"""[{ "name": "{{Caminho}}" }]""", true)]
    [InlineData("[]", false)]
    public async Task Apaga_pelo_caminho_e_diz_se_havia_o_que_apagar(string corpo, bool apagou)
    {
        Responder(200, corpo);

        Assert.Equal(apagou, await Armazenamento.ApagarAsync(Caminho, Cancelamento));

        var pedido = Assert.Single(_servidor.Pedidos);
        Assert.Equal("DELETE /storage/v1/object/documentos", pedido.Destino);
        Assert.Equal($$"""{"prefixes":["{{Caminho}}"]}""", pedido.Corpo);
    }

    [Theory]
    [InlineData(400, NaoAchou)]
    [InlineData(404, NaoAchou)]
    [InlineData(404, """{ "code": "NoSuchKey", "message": "The resource was not found" }""")]
    public async Task Arquivo_ausente_nao_e_falha(int status, string corpo)
    {
        Responder(status, corpo);

        Assert.Null(await Armazenamento.CriarLinkAsync(Caminho, Validade, null, Cancelamento));
        Assert.False(await Armazenamento.ApagarAsync(Caminho, Cancelamento));
    }

    [Fact]
    public async Task Baixa_o_conteudo_ate_o_tamanho_pedido()
    {
        var conteudo = new byte[300_000];
        Random.Shared.NextBytes(conteudo);
        _servidor.AoPedir = async contexto =>
        {
            // Sem dizer o tamanho antes.
            await contexto.Response.Body.WriteAsync(conteudo.AsMemory(0, 100_000), Cancelamento);
            await contexto.Response.Body.FlushAsync(Cancelamento);
            await contexto.Response.Body.WriteAsync(conteudo.AsMemory(100_000), Cancelamento);
        };
        using var exato = new MemoryStream();
        using var menor = new MemoryStream();

        Assert.Equal(
            Download.Completo,
            await Armazenamento.BaixarAsync(Caminho, exato, conteudo.Length, Cancelamento));
        Assert.Equal(
            Download.GrandeDemais,
            await Armazenamento.BaixarAsync(Caminho, menor, conteudo.Length - 1, Cancelamento));

        Assert.Equal(conteudo, exato.ToArray());
        Assert.True(menor.Length < conteudo.Length);
        Assert.All(_servidor.Pedidos, p => Assert.Equal(
            new ServidorHttpLocal.Pedido(
                $"GET /storage/v1/object/documentos/{Caminho}", Chave, null, ""),
            p));
    }

    [Theory]
    [InlineData(400, NaoAchou, true)]
    [InlineData(400, """{ "statusCode": "404", "error": "Bucket not found" }""", false)]
    [InlineData(401, """{ "statusCode": "401", "error": "Invalid" }""", false)]
    [InlineData(500, NaoAchou, false)]
    public async Task Download_separa_arquivo_ausente_de_falha(int status, string corpo, bool ausente)
    {
        Responder(status, corpo);
        var pedido = Armazenamento.BaixarAsync(Caminho, Stream.Null, 1, Cancelamento);

        if (ausente)
        {
            Assert.Equal(Download.NaoExiste, await pedido);
            Assert.Empty(_log.Linhas);
        }
        else
        {
            await Assert.ThrowsAsync<ArmazenamentoException>(() => pedido);
            Assert.Equal([$"O armazenamento respondeu {status} ao pedido de download."], _log.Linhas);
        }
    }

    [Fact]
    public async Task Download_que_cai_ou_para_no_meio_e_falha()
    {
        _servidor.AoPedir = async contexto =>
        {
            contexto.Response.ContentLength = 100;
            await contexto.Response.Body.WriteAsync(new byte[10], Cancelamento);
            await contexto.Response.Body.FlushAsync(Cancelamento);
            contexto.Abort();
        };
        var queda = await Assert.ThrowsAsync<ArmazenamentoException>(() =>
            Armazenamento.BaixarAsync(Caminho, Stream.Null, 100, Cancelamento));
        Assert.False(queda.Demorou);

        _servidor.AoPedir = async contexto =>
        {
            await contexto.Response.Body.FlushAsync(Cancelamento);
            await Task.Delay(TimeSpan.FromSeconds(30), contexto.RequestAborted);
        };
        await using var apressado = Conectar(_servidor.Url, "00:00:00.200");
        var demora = await Assert.ThrowsAsync<ArmazenamentoException>(() =>
            apressado.GetRequiredService<IArmazenamento>()
                .BaixarAsync(Caminho, Stream.Null, 100, Cancelamento));
        Assert.True(demora.Demorou);
    }

    [Theory]
    [InlineData(400, """{ "statusCode": "404", "error": "Bucket not found" }""", 503)]
    [InlineData(400, """{ "statusCode": "403", "error": "Unauthorized" }""", 503)]
    [InlineData(404, "<html>", 503)]
    [InlineData(500, NaoAchou, 503)]
    [InlineData(504, "", 504)]
    [InlineData(200, "{}", 503)]
    [InlineData(200, "[]", 503)]
    [InlineData(200, """{ "signedURL": "https://outro.exemplo/x" }""", 503)]
    public async Task Resposta_inesperada_e_falha_sem_o_corpo_nem_a_chave(
        int status, string corpo, int esperado)
    {
        Responder(status, corpo);

        var erro = await Assert.ThrowsAsync<ArmazenamentoException>(() =>
            Armazenamento.CriarLinkAsync(Caminho, Validade, null, Cancelamento));

        Assert.Equal(esperado, (int)Api.Erros.Problemas.De(erro.Falha).Status);
        Assert.Equal([$"O armazenamento respondeu {status} ao pedido de link."], _log.Linhas);
    }

    [Fact]
    public async Task Nao_segue_redirecionamento_porque_a_chave_iria_junto()
    {
        _servidor.AoPedir = contexto =>
        {
            contexto.Response.Redirect("/outro");
            return Task.CompletedTask;
        };

        await Assert.ThrowsAsync<ArmazenamentoException>(() =>
            Armazenamento.CriarLinkAsync(Caminho, Validade, null, Cancelamento));

        Assert.Single(_servidor.Pedidos);
    }

    [Fact]
    public async Task Servidor_lento_ou_fora_do_ar_vira_falha_e_cancelamento_nao()
    {
        _servidor.AoPedir = contexto => Task.Delay(TimeSpan.FromSeconds(30), contexto.RequestAborted);
        await using var apressado = Conectar(_servidor.Url, "00:00:00.200");
        await using var foraDoAr = Conectar("http://127.0.0.1:1");

        Assert.Equal("O armazenamento não respondeu a tempo.", await FalharAsync(apressado));
        Assert.Equal("O armazenamento falhou.", await FalharAsync(foraDoAr));
        using var desistencia = CancellationTokenSource.CreateLinkedTokenSource(Cancelamento);
        desistencia.CancelAfter(TimeSpan.FromMilliseconds(100));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Armazenamento.EnviarAsync(Caminho, "application/pdf", Conteudo("x"), desistencia.Token));

        static async Task<string> FalharAsync(ServiceProvider servicos) =>
            (await Assert.ThrowsAsync<ArmazenamentoException>(() =>
                servicos.GetRequiredService<IArmazenamento>().EnviarAsync(
                    Caminho, "application/pdf", Conteudo("x"), Cancelamento))).Message;
    }

    [Fact]
    public async Task Nem_a_chave_nem_o_link_vao_para_o_log()
    {
        Responder(200, LinkAssinado);
        await Armazenamento.CriarLinkAsync(Caminho, Validade, "nome.docx", Cancelamento);
        Responder(500, $"{Chave} {Token}");
        await Assert.ThrowsAsync<ArmazenamentoException>(() =>
            Armazenamento.EnviarAsync(Caminho, "application/pdf", Conteudo("x"), Cancelamento));

        Assert.Equal(["O armazenamento respondeu 500 ao pedido de envio."], _log.Linhas);
    }

    private void Responder(int status, string corpo) => _servidor.Responder(status, corpo);

    private ServiceProvider Conectar(string url, string prazo = "00:00:10")
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(ApiDeTeste.ConfiguracaoMinima)
            {
                ["Supabase:Url"] = url,
                ["Supabase:ServiceKey"] = Chave,
                ["Supabase:Prazo"] = prazo,
                ["Supabase:PrazoDoEnvio"] = prazo,
            })
            .Build();
        return new ServiceCollection()
            .AddInfrastructure(config)
            .AddLogging(l => l.SetMinimumLevel(LogLevel.Trace).AddProvider(_log))
            .BuildServiceProvider();
    }

    private static MemoryStream Conteudo(string texto) => new(Encoding.UTF8.GetBytes(texto));
}
