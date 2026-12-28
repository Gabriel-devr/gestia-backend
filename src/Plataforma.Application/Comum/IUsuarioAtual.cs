namespace Plataforma.Application.Comum;

/// <summary>Quem está fazendo o pedido.</summary>
public interface IUsuarioAtual
{
    /// <summary>Nulo quando não há ninguém autenticado.</summary>
    Guid? Id { get; }
}
