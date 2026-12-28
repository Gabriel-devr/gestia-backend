using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Comum;

/// <summary>Quem está fazendo o pedido. Tudo nulo quando a rota é pública ou não há ninguém.</summary>
public interface IUsuarioAtual
{
    Guid? Id { get; }

    PapelSistema? Papel { get; }

    /// <summary>Nulo também no SuperAdmin.</summary>
    Guid? OrganizacaoId { get; }
}
