using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;
using Plataforma.Application.Acesso;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Api.Seguranca;

/// <summary>
/// Limita as tentativas de login em uma mesma conta, para trocar de IP não ajudar a adivinhar a senha.
/// Vale também para e-mail sem conta: a recusa não revela nada.
/// </summary>
/// <remarks>É um filtro porque o e-mail vem no corpo, que o limite por IP não lê.</remarks>
public sealed class LimitePorEmail(IOptions<OpcoesLimites> opcoes) : IDisposable
{
    private readonly PartitionedRateLimiter<string> _limite =
        PartitionedRateLimiter.Create<string, string>(email =>
            RateLimitPartition.GetFixedWindowLimiter(
                email, _ => Limites.PorMinuto(opcoes.Value.LoginPorEmail)));

    public static ValueTask<object?> FiltrarAsync(
        EndpointFilterInvocationContext pedido, EndpointFilterDelegate proximo)
    {
        var http = pedido.HttpContext;
        var email = Usuario.NormalizarEmail(
            pedido.Arguments.OfType<Credenciais>().FirstOrDefault()?.Email);
        using var passe = http.RequestServices.GetRequiredService<LimitePorEmail>()
            ._limite.AttemptAcquire(email);
        if (passe.IsAcquired || email.Length == 0)
        {
            return proximo(pedido);
        }

        Limites.InformarEspera(http, passe);
        return ValueTask.FromResult<object?>(
            TypedResults.StatusCode(StatusCodes.Status429TooManyRequests));
    }

    public void Dispose() => _limite.Dispose();
}
