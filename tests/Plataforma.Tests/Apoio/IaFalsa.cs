using System.Collections.Concurrent;
using Plataforma.Application.Indexacao;
using Plataforma.Infrastructure.Ia;

namespace Plataforma.Tests.Apoio;

/// <summary>Faz o papel do serviço de IA. O teste escolhe a falha ou o que acontece no meio do pedido.</summary>
public sealed class IaFalsa : IGeradorEmbedding, IClienteLlm, IModelosDeIa
{
    public const string DuasPerguntas =
        """{ "perguntas": ["Qual é o prazo de entrega?", "Quem aprova o aditivo?"] }""";

    public ConcurrentQueue<(string Titulo, string Texto)> Textos { get; } = new();

    public ConcurrentQueue<PedidoAoLlm> Pedidos { get; } = new();

    /// <summary>Roda a cada vetor pedido, com a posição do pedido a partir de 1.</summary>
    public Func<int, CancellationToken, Task>? NoEmbedding { get; set; }

    public Func<CancellationToken, Task<string>>? NoLlm { get; set; }

    public IReadOnlyList<FalhaDeModelo> ModelosComFalha { get; set; } = [];

    public void Reiniciar()
    {
        Textos.Clear();
        Pedidos.Clear();
        NoEmbedding = null;
        NoLlm = null;
    }

    public async Task<float[]> DoDocumentoAsync(
        string titulo, string texto, CancellationToken cancelamento)
    {
        cancelamento.ThrowIfCancellationRequested();
        Textos.Enqueue((titulo, texto));
        if (NoEmbedding is { } acao)
        {
            await acao(Textos.Count, cancelamento);
        }

        return Exemplos.Vetor(Textos.Count % 768);
    }

    public async Task<string> GerarJsonAsync(PedidoAoLlm pedido, CancellationToken cancelamento)
    {
        cancelamento.ThrowIfCancellationRequested();
        Pedidos.Enqueue(pedido);
        return NoLlm is { } acao ? await acao(cancelamento) : DuasPerguntas;
    }

    public Task<IReadOnlyList<FalhaDeModelo>> ConferirAsync(
        CancellationToken cancelamento) => Task.FromResult(ModelosComFalha);
}
