using Plataforma.Api;
using Plataforma.Api.Endpoints;
using Plataforma.Api.Pipeline;
using Plataforma.Application;
using Plataforma.Infrastructure;
using Plataforma.Infrastructure.Configuracao;
using Plataforma.Infrastructure.Seed;

ArquivoEnv.CarregarSeLocal();

var builder = WebApplication.CreateBuilder(args);

if (args is [ComandoSeed.Nome, .. var argumentos])
{
    return await ComandoSeed.ExecutarAsync(
        argumentos, builder.Configuration, builder.Environment, Console.Out);
}

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApi(builder.Configuration);

if (builder.Environment.IsProduction())
{
    builder.Logging.ClearProviders();
    builder.Logging.AddJsonConsole(o =>
    {
        o.UseUtcTimestamp = true;
        o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
        // O traceId devolvido no erro 500 chega às linhas do log pelos escopos.
        o.IncludeScopes = true;
    });
}

var app = builder.Build();

app.UsePipeline();
app.MapHealthChecks("/health").AllowAnonymous();
var api = app.MapGroup("/api");
api.MapAcesso();
api.MapPlataforma();
api.MapUsuarios();
api.MapEquipes();
api.MapDocumentos();
api.MapAssistente();
api.MapDecisoes();
api.MapAcoes();
api.MapPaineis();
api.MapRelatorios();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "API da Gestia"));
}

app.Run();
return 0;
