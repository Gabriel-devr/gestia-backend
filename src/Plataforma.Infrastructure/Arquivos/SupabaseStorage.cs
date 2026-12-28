using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Plataforma.Application.Documentos;

namespace Plataforma.Infrastructure.Arquivos;

/// <summary>Guarda os arquivos no Supabase Storage.</summary>
/// <remarks>
/// A resposta do serviço e o link nunca vão para o log nem para uma exceção: quem tem o link abre o
/// arquivo.
/// </remarks>
internal sealed partial class SupabaseStorage(
    HttpClient http, IOptions<OpcoesSupabase> opcoes, ILogger<SupabaseStorage> log) : IArmazenamento
{
    private const string RaizDoLink = "/object/sign/";

    private readonly string _raiz = $"{opcoes.Value.Url.TrimEnd('/')}/storage/v1";
    private readonly string _bucket = Uri.EscapeDataString(opcoes.Value.Bucket);

    public static void Configurar(IServiceProvider servicos, HttpClient http)
    {
        var opcoes = servicos.GetRequiredService<IOptions<OpcoesSupabase>>().Value;
        http.DefaultRequestHeaders.Add("apikey", opcoes.ServiceKey);
        // Cada pedido tem o próprio prazo.
        http.Timeout = Timeout.InfiniteTimeSpan;
        http.MaxResponseContentBufferSize = 64 * 1024;
    }

    public async Task EnviarAsync(
        string caminho, string mimeType, Stream conteudo, CancellationToken cancelamento)
    {
        using var corpo = new StreamContent(conteudo);
        corpo.Headers.ContentType = new MediaTypeHeaderValue(mimeType);
        var resposta = await PedirAsync(
            HttpMethod.Post, $"/object/{_bucket}/{caminho}", corpo, opcoes.Value.PrazoDoEnvio,
            cancelamento);
        ExigirSucesso(resposta, "envio");
    }

    public async Task<Uri?> CriarLinkAsync(
        string caminho, TimeSpan validade, string? baixarComo, CancellationToken cancelamento)
    {
        const string operacao = "link";
        using var corpo = JsonContent.Create(new { expiresIn = (int)validade.TotalSeconds });
        var resposta = await PedirAsync(
            HttpMethod.Post, $"{RaizDoLink}{_bucket}/{caminho}", corpo, opcoes.Value.Prazo,
            cancelamento);
        if (ArquivoNaoExiste(resposta))
        {
            return null;
        }

        ExigirSucesso(resposta, operacao);
        // O endereço vem relativo à raiz do serviço e já traz o token na query.
        if (Ler(resposta.Corpo, "signedURL") is not { } link
            || !link.StartsWith(RaizDoLink, StringComparison.Ordinal))
        {
            throw Falhou(operacao, resposta.Status);
        }

        var download = baixarComo is null ? "" : $"&download={Uri.EscapeDataString(baixarComo)}";
        return new Uri(_raiz + link + download);
    }

    public async Task<Download> BaixarAsync(
        string caminho, Stream destino, long tamanhoMaximo, CancellationToken cancelamento)
    {
        using var pedido = new HttpRequestMessage(
            HttpMethod.Get, $"{_raiz}/object/{_bucket}/{caminho}");
        return await ComPrazoAsync(opcoes.Value.PrazoDoEnvio, cancelamento, async limite =>
        {
            using var resposta = await http.SendAsync(
                pedido, HttpCompletionOption.ResponseHeadersRead, limite);
            if (!resposta.IsSuccessStatusCode)
            {
                await resposta.Content.LoadIntoBufferAsync(http.MaxResponseContentBufferSize, limite);
                var recusa = new Resposta(
                    resposta.StatusCode, await resposta.Content.ReadAsStringAsync(limite));
                return ArquivoNaoExiste(recusa)
                    ? Download.NaoExiste
                    : throw Falhou("download", recusa.Status);
            }

            await using var conteudo = await resposta.Content.ReadAsStreamAsync(limite);
            var parte = new byte[64 * 1024];
            long total = 0;
            while (await conteudo.ReadAsync(parte, limite) is > 0 and var lidos)
            {
                total += lidos;
                if (total > tamanhoMaximo)
                {
                    return Download.GrandeDemais;
                }

                await destino.WriteAsync(parte.AsMemory(0, lidos), limite);
            }

            return Download.Completo;
        });
    }

    public async Task<bool> ApagarAsync(string caminho, CancellationToken cancelamento)
    {
        using var corpo = JsonContent.Create(new { prefixes = new[] { caminho } });
        var resposta = await PedirAsync(
            HttpMethod.Delete, $"/object/{_bucket}", corpo, opcoes.Value.Prazo, cancelamento);
        if (ArquivoNaoExiste(resposta))
        {
            return false;
        }

        ExigirSucesso(resposta, "exclusão");
        return ApagouAlgum(resposta.Corpo);
    }

    private async Task<Resposta> PedirAsync(
        HttpMethod metodo,
        string endereco,
        HttpContent corpo,
        TimeSpan prazo,
        CancellationToken cancelamento)
    {
        using var pedido = new HttpRequestMessage(metodo, _raiz + endereco) { Content = corpo };
        return await ComPrazoAsync(prazo, cancelamento, async limite =>
        {
            using var resposta = await http.SendAsync(pedido, limite);
            return new Resposta(
                resposta.StatusCode, await resposta.Content.ReadAsStringAsync(limite));
        });
    }

    private async Task<T> ComPrazoAsync<T>(
        TimeSpan prazo, CancellationToken cancelamento, Func<CancellationToken, Task<T>> pedir)
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancelamento);
        limite.CancelAfter(prazo);
        try
        {
            return await pedir(limite.Token);
        }
        catch (OperationCanceledException) when (!cancelamento.IsCancellationRequested)
        {
            SemResposta("passou do prazo");
            throw new ArmazenamentoException(demorou: true);
        }
        catch (Exception erro) when (erro is HttpRequestException or IOException
            && !cancelamento.IsCancellationRequested)
        {
            SemResposta((erro as HttpRequestException)?.HttpRequestError.ToString() ?? "conexão");
            throw new ArmazenamentoException(demorou: false);
        }
    }

    /// <summary>
    /// O serviço responde 400, e não 404, e diz no corpo o que não achou. Bucket que não existe é
    /// configuração errada, e não arquivo ausente.
    /// </summary>
    private static bool ArquivoNaoExiste(Resposta resposta) =>
        resposta.Status is HttpStatusCode.BadRequest or HttpStatusCode.NotFound
        && (Ler(resposta.Corpo, "statusCode") == "404"
            || Ler(resposta.Corpo, "error") == "not_found"
            || Ler(resposta.Corpo, "code") == "NoSuchKey")
        && !resposta.Corpo.Contains("bucket", StringComparison.OrdinalIgnoreCase);

    /// <summary>O serviço responde 200 também quando não acha nada: a lista dos apagados vem vazia.</summary>
    private static bool ApagouAlgum(string corpo)
    {
        try
        {
            using var json = JsonDocument.Parse(corpo);
            return json.RootElement.ValueKind == JsonValueKind.Array
                && json.RootElement.GetArrayLength() > 0;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private void ExigirSucesso(Resposta resposta, string operacao)
    {
        if ((int)resposta.Status is < 200 or > 299)
        {
            throw Falhou(operacao, resposta.Status);
        }
    }

    private ArmazenamentoException Falhou(string operacao, HttpStatusCode status)
    {
        Recusou(operacao, (int)status);
        return new ArmazenamentoException(
            demorou: status is HttpStatusCode.GatewayTimeout or HttpStatusCode.RequestTimeout);
    }

    /// <summary>Um campo do JSON como texto. Nulo se não há o campo ou o corpo não é um objeto.</summary>
    private static string? Ler(string corpo, string campo)
    {
        try
        {
            using var json = JsonDocument.Parse(corpo);
            return json.RootElement.ValueKind == JsonValueKind.Object
                && json.RootElement.TryGetProperty(campo, out var valor)
                    ? valor.ToString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "O armazenamento respondeu {Status} ao pedido de {Operacao}.")]
    private partial void Recusou(string operacao, int status);

    [LoggerMessage(Level = LogLevel.Error, Message = "O armazenamento não respondeu: {Motivo}.")]
    private partial void SemResposta(string motivo);

    private sealed record Resposta(HttpStatusCode Status, string Corpo);
}
