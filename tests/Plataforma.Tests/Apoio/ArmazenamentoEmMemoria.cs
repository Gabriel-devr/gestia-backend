using System.Collections.Concurrent;
using Plataforma.Application.Documentos;

namespace Plataforma.Tests.Apoio;

/// <summary>Faz o papel do serviço de arquivos. O teste escolhe o que acontece no meio do envio.</summary>
public sealed class ArmazenamentoEmMemoria : IArmazenamento
{
    public ConcurrentDictionary<string, (string MimeType, byte[] Conteudo)> Arquivos { get; } = new();

    /// <summary>Links pedidos: caminho, validade e nome para baixar.</summary>
    public ConcurrentQueue<(string Caminho, TimeSpan Validade, string? BaixarComo)> Links { get; } = new();

    /// <summary>Roda depois de o arquivo chegar e antes de o envio terminar.</summary>
    public Func<CancellationToken, Task>? NoEnvio { get; set; }

    /// <summary>Roda antes de o arquivo chegar.</summary>
    public Func<CancellationToken, Task>? AntesDeChegar { get; set; }

    /// <summary>Roda antes de entregar o arquivo.</summary>
    public Func<CancellationToken, Task>? NoDownload { get; set; }

    /// <summary>Roda antes de apagar.</summary>
    public Action? NaExclusao { get; set; }

    /// <summary>Falha de todo pedido de link.</summary>
    public Exception? FalhaNoLink { get; set; }

    public async Task EnviarAsync(
        string caminho, string mimeType, Stream conteudo, CancellationToken cancelamento)
    {
        if (AntesDeChegar is { } antes)
        {
            await antes(cancelamento);
        }

        using var copia = new MemoryStream();
        await conteudo.CopyToAsync(copia, cancelamento);
        Assert.True(Arquivos.TryAdd(caminho, (mimeType, copia.ToArray())), $"{caminho} já existe.");
        if (NoEnvio is { } acao)
        {
            await acao(cancelamento);
        }
    }

    public async Task<Download> BaixarAsync(
        string caminho, Stream destino, long tamanhoMaximo, CancellationToken cancelamento)
    {
        if (NoDownload is { } acao)
        {
            await acao(cancelamento);
        }

        if (!Arquivos.TryGetValue(caminho, out var arquivo))
        {
            return Download.NaoExiste;
        }

        await destino.WriteAsync(arquivo.Conteudo, cancelamento);
        return Download.Completo;
    }

    public Task<Uri?> CriarLinkAsync(
        string caminho, TimeSpan validade, string? baixarComo, CancellationToken cancelamento)
    {
        if (FalhaNoLink is { } falha)
        {
            throw falha;
        }

        Links.Enqueue((caminho, validade, baixarComo));
        return Task.FromResult(
            Arquivos.ContainsKey(caminho) ? new Uri($"https://arquivos.exemplo/{caminho}?token=a%20b") : null);
    }

    public Task<bool> ApagarAsync(string caminho, CancellationToken cancelamento)
    {
        cancelamento.ThrowIfCancellationRequested();
        NaExclusao?.Invoke();
        return Task.FromResult(Arquivos.TryRemove(caminho, out _));
    }
}
