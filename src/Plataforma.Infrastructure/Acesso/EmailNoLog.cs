using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Plataforma.Application.Acesso;

namespace Plataforma.Infrastructure.Acesso;

/// <summary>
/// Escreve o link no log enquanto não há envio de e-mail. É o único segredo que o log recebe: quem o lê
/// consegue trocar a senha da pessoa enquanto o link valer.
/// </summary>
internal sealed partial class EmailNoLog(IOptions<OpcoesFront> front, ILogger<EmailNoLog> log)
    : IEnviadorEmail
{
    public Task EnviarNovaSenhaAsync(
        Guid usuarioId, string email, string token, CancellationToken cancelamento)
    {
        LinkDeNovaSenha(
            usuarioId, $"{front.Value.Url.TrimEnd('/')}/redefinir-senha?token={token}");
        return Task.CompletedTask;
    }

    [LoggerMessage(
        Level = LogLevel.Information, Message = "Link de nova senha de {UsuarioId}: {Link}")]
    private partial void LinkDeNovaSenha(Guid usuarioId, string link);
}
