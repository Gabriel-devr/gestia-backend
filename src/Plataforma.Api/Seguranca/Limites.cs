using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Plataforma.Api.Seguranca;

/// <summary>Pedidos por minuto em cada rota pública.</summary>
public sealed class OpcoesLimites
{
    public int Login { get; set; } = 10;

    /// <summary>Por conta, venha o pedido de onde vier.</summary>
    public int LoginPorEmail { get; set; } = 10;

    public int Cadastro { get; set; } = 5;

    public int EsqueciSenha { get; set; } = 5;

    public int RedefinirSenha { get; set; } = 5;

    public int Renovar { get; set; } = 30;

    public bool Validas =>
        new[] { Login, LoginPorEmail, Cadastro, EsqueciSenha, RedefinirSenha, Renovar }
            .All(limite => limite > 0);
}

/// <summary>Limites de tentativas por IP. O IP já é o de quem pediu, e não o do proxy.</summary>
public static class Limites
{
    public const string Login = "login";
    public const string Cadastro = "cadastro";
    public const string EsqueciSenha = "esqueci-senha";
    public const string RedefinirSenha = "redefinir-senha";
    public const string Renovar = "renovar";

    private static readonly TimeSpan Janela = TimeSpan.FromMinutes(1);

    internal static void Configurar(RateLimiterOptions opcoes)
    {
        opcoes.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        opcoes.OnRejected = (recusa, _) =>
        {
            InformarEspera(recusa.HttpContext, recusa.Lease);
            return ValueTask.CompletedTask;
        };
        PorIp(Login, o => o.Login);
        PorIp(Cadastro, o => o.Cadastro);
        PorIp(EsqueciSenha, o => o.EsqueciSenha);
        PorIp(RedefinirSenha, o => o.RedefinirSenha);
        PorIp(Renovar, o => o.Renovar);

        void PorIp(string nome, Func<OpcoesLimites, int> limite) =>
            opcoes.AddPolicy(nome, http =>
            {
                var limites = http.RequestServices
                    .GetRequiredService<IOptions<OpcoesLimites>>().Value;
                return RateLimitPartition.GetFixedWindowLimiter(
                    http.Connection.RemoteIpAddress?.ToString() ?? "sem-ip",
                    _ => PorMinuto(limite(limites)));
            });
    }

    internal static FixedWindowRateLimiterOptions PorMinuto(int pedidos) =>
        new() { PermitLimit = pedidos, Window = Janela };

    internal static void InformarEspera(HttpContext http, RateLimitLease recusa)
    {
        if (recusa.TryGetMetadata(MetadataName.RetryAfter, out var espera))
        {
            http.Response.Headers.RetryAfter =
                Math.Ceiling(espera.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        }
    }
}
