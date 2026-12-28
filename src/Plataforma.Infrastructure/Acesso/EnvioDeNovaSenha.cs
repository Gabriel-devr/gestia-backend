using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Plataforma.Application.Acesso;

namespace Plataforma.Infrastructure.Acesso;

/// <summary>Atende os pedidos de "Esqueci a senha" depois que a rota já respondeu.</summary>
internal sealed partial class EnvioDeNovaSenha(
    PedidosDeNovaSenha pedidos, IServiceScopeFactory escopos, ILogger<EnvioDeNovaSenha> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var email in pedidos.LerAsync(stoppingToken))
        {
            try
            {
                await using var escopo = escopos.CreateAsyncScope();
                await escopo.ServiceProvider.GetRequiredService<EnviarLinkDeNovaSenha>()
                    .ExecutarAsync(email, stoppingToken);
            }
            catch (Exception erro) when (!stoppingToken.IsCancellationRequested)
            {
                // Um pedido com problema não pode parar os seguintes.
                Falhou(erro);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "O link de nova senha não foi enviado.")]
    private partial void Falhou(Exception erro);
}
