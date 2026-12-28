using Microsoft.Extensions.Options;

namespace Plataforma.Application.Indexacao;

/// <summary>
/// Espaça os pedidos da indexação ao serviço de IA, para um documento longo não gastar sozinho a cota do
/// minuto. Serve a um documento por vez.
/// </summary>
public sealed class RitmoDaIndexacao(TimeProvider tempo, IOptions<OpcoesIndexacao> opcoes)
{
    private readonly TimeSpan _intervalo = TimeSpan.FromMinutes(1) / opcoes.Value.PedidosPorMinuto;
    private long? _ultimo;

    public async Task EsperarAVezAsync(CancellationToken cancelamento)
    {
        cancelamento.ThrowIfCancellationRequested();
        if (_ultimo is { } ultimo && _intervalo - tempo.GetElapsedTime(ultimo) is var falta
            && falta > TimeSpan.Zero)
        {
            await Task.Delay(falta, tempo, cancelamento);
        }

        _ultimo = tempo.GetTimestamp();
    }
}
