using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Plataforma.Api.Seguranca;

namespace Plataforma.Api.Pipeline;

/// <summary>
/// Uma linha de log por pedido. A query string fica de fora, porque pode levar o que a pessoa
/// digitou.
/// </summary>
public sealed partial class RegistroDePedidos(
    RequestDelegate proximo, ILogger<RegistroDePedidos> log)
{
    public async Task InvokeAsync(HttpContext contexto)
    {
        var inicio = Stopwatch.GetTimestamp();
        try
        {
            await proximo(contexto);
        }
        finally
        {
            Pedido(
                contexto.Request.Method,
                Rota(contexto),
                contexto.Response.StatusCode,
                Stopwatch.GetElapsedTime(inicio).TotalMilliseconds,
                contexto.User.FindFirst(Declaracoes.Usuario)?.Value,
                contexto.User.FindFirst(Declaracoes.Organizacao)?.Value,
                IdDoRastro(contexto));
        }
    }

    public static string IdDoRastro(HttpContext contexto) =>
        Activity.Current?.TraceId.ToString() ?? contexto.TraceIdentifier;

    private static string? Rota(HttpContext contexto)
    {
        // O tratamento de exceção limpa o endpoint do pedido e guarda o original aqui.
        var endpoint = contexto.GetEndpoint()
            ?? contexto.Features.Get<IExceptionHandlerFeature>()?.Endpoint;
        return (endpoint as RouteEndpoint)?.RoutePattern.RawText;
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "{Metodo} {Rota} respondeu {Status} em {DuracaoMs:0} ms: usuario={UsuarioId} "
            + "empresa={EmpresaId} traceId={TraceId}")]
    private partial void Pedido(
        string metodo, string? rota, int status, double duracaoMs,
        string? usuarioId, string? empresaId, string traceId);
}
