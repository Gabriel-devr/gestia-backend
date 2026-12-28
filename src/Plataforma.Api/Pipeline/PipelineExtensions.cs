using Microsoft.AspNetCore.Diagnostics;
using Plataforma.Api.Erros;
using Plataforma.Api.Seguranca;

namespace Plataforma.Api.Pipeline;

public static class PipelineExtensions
{
    /// <summary>Monta o caminho de um pedido. A ordem das chamadas importa.</summary>
    public static void UsePipeline(this WebApplication app)
    {
        if (app.Environment.IsProduction())
        {
            app.UseMiddleware<IpDoCliente>();
        }

        app.UseMiddleware<RegistroDePedidos>();
        app.UseExceptionHandler(erro => erro.Run(ResponderExcecaoAsync));
        app.UseStatusCodePages(c => Problemas.EscreverAsync(
            c.HttpContext,
            Problemas.DoFramework(c.HttpContext.Response.StatusCode, c.HttpContext.Request)));
        app.Use(ProtegerRespostas);
        app.UseRouting();
        // Antes da autenticação, para o navegador conseguir ler também os 401 e 403.
        app.UseCors();
        app.UseAuthentication();
        app.UseRateLimiter();
        app.Use(UsuarioDoPedido.IdentificarAsync);
        app.UseAuthorization();
    }

    private static Task ResponderExcecaoAsync(HttpContext contexto)
    {
        var excecao = contexto.Features.Get<IExceptionHandlerFeature>()?.Error;
        var status = (excecao as BadHttpRequestException)?.StatusCode
            ?? StatusCodes.Status500InternalServerError;
        var problema = Problemas.DoFramework(status, contexto.Request);

        if (status == StatusCodes.Status500InternalServerError)
        {
            problema = problema with { TraceId = RegistroDePedidos.IdDoRastro(contexto) };
        }

        return Problemas.EscreverAsync(contexto, problema);
    }

    private static Task ProtegerRespostas(HttpContext contexto, RequestDelegate proximo)
    {
        if (contexto.Request.Path.StartsWithSegments("/api"))
        {
            // Só no início da resposta, porque o tratamento de exceção apaga os cabeçalhos.
            contexto.Response.OnStarting(() =>
            {
                contexto.Response.Headers.CacheControl = "no-store";
                contexto.Response.Headers.XContentTypeOptions = "nosniff";
                return Task.CompletedTask;
            });
        }

        return proximo(contexto);
    }
}
