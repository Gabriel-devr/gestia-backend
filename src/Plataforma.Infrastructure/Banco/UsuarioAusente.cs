using Plataforma.Application.Comum;

namespace Plataforma.Infrastructure.Banco;

/// <summary>Vale enquanto nada identifica quem faz o pedido.</summary>
internal sealed class UsuarioAusente : IUsuarioAtual
{
    public Guid? Id => null;
}
