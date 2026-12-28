using System.Threading.Channels;

namespace Plataforma.Application.Acesso;

/// <summary>
/// Pedidos de "Esqueci a senha" à espera do serviço de fundo. A rota responde sem consultar o banco, e
/// por isso o tempo dela é o mesmo exista ou não a conta.
/// </summary>
public sealed class PedidosDeNovaSenha
{
    private readonly Channel<string> _emails = Channel.CreateBounded<string>(100);

    /// <summary>Falso quando a fila está cheia, e o pedido se perde.</summary>
    public bool Registrar(string email) => _emails.Writer.TryWrite(email);

    public IAsyncEnumerable<string> LerAsync(CancellationToken cancelamento) =>
        _emails.Reader.ReadAllAsync(cancelamento);
}
