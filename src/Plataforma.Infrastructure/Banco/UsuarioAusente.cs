using Plataforma.Application.Comum;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Infrastructure.Banco;

/// <summary>Vale onde nada identifica quem faz o pedido, como nos serviços de fundo.</summary>
internal sealed class UsuarioAusente : IUsuarioAtual
{
    public Guid? Id => null;

    public PapelSistema? Papel => null;

    public Guid? OrganizacaoId => null;
}
