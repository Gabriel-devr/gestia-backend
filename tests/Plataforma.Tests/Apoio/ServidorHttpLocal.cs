using System.Collections.Concurrent;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Plataforma.Tests.Apoio;

/// <summary>Imita um serviço externo nesta máquina. Guarda os pedidos e responde o que o teste mandar.</summary>
public sealed class ServidorHttpLocal : IAsyncDisposable
{
    private readonly WebApplication _servidor;

    public ServidorHttpLocal()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        _servidor = builder.Build();
        _servidor.Run(async contexto =>
        {
            using var corpo = new MemoryStream();
            await contexto.Request.Body.CopyToAsync(corpo, contexto.RequestAborted);
            Pedidos.Enqueue(new Pedido(
                $"{contexto.Request.Method} {contexto.Request.Path}",
                contexto.Request.Headers["apikey"].ToString()
                    + contexto.Request.Headers["x-goog-api-key"],
                contexto.Request.ContentType,
                Encoding.UTF8.GetString(corpo.ToArray())));
            await AoPedir(contexto);
        });
    }

    public ConcurrentQueue<Pedido> Pedidos { get; } = new();

    public RequestDelegate AoPedir { get; set; } = _ => Task.CompletedTask;

    public string Url => _servidor.Urls.Single();

    public Task IniciarAsync() => _servidor.StartAsync(TestContext.Current.CancellationToken);

    public void Responder(int status, string corpo) => AoPedir = contexto =>
    {
        contexto.Response.StatusCode = status;
        return contexto.Response.WriteAsync(corpo, contexto.RequestAborted);
    };

    public ValueTask DisposeAsync() => _servidor.DisposeAsync();

    public sealed record Pedido(string Destino, string Chave, string? Tipo, string Corpo);
}
