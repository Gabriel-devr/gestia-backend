using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Acesso;

/// <summary>Cria o token de acesso, que vai no cabeçalho de cada pedido.</summary>
public interface IEmissorDeToken
{
    string Emitir(Usuario usuario, Guid sessaoId);
}
