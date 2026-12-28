namespace Plataforma.Application.Acesso;

public interface IEnviadorEmail
{
    /// <summary>Entrega à pessoa o link que leva o token.</summary>
    Task EnviarNovaSenhaAsync(Guid usuarioId, string email, string token, CancellationToken cancelamento);
}
