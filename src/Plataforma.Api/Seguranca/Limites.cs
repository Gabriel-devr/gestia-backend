using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Plataforma.Api.Seguranca;

/// <summary>Pedidos por minuto nas rotas públicas e nas que gastam a cota do serviço de IA.</summary>
public sealed class OpcoesLimites
{
    public int Login { get; set; } = 10;

    /// <summary>Por conta, venha o pedido de onde vier.</summary>
    public int LoginPorEmail { get; set; } = 10;

    public int Cadastro { get; set; } = 5;

    public int EsqueciSenha { get; set; } = 5;

    public int RedefinirSenha { get; set; } = 5;

    public int Renovar { get; set; } = 30;

    /// <summary>Ao assistente, por pessoa.</summary>
    public int Pergunta { get; set; } = 10;

    /// <summary>Gerados por pessoa.</summary>
    public int Relatorio { get; set; } = 3;

    public bool Validas =>
        new[]
        {
            Login, LoginPorEmail, Cadastro, EsqueciSenha, RedefinirSenha, Renovar, Pergunta, Relatorio,
        }.All(limite => limite > 0);
}

/// <summary>
/// Limites por IP nas rotas públicas, em que o IP já é o de quem pediu, e não o do proxy. Nas demais, por
/// pessoa.
/// </summary>
public static class Limites
{
    public const string Login = "login";
    public const string Cadastro = "cadastro";
    public const string EsqueciSenha = "esqueci-senha";
    public const string RedefinirSenha = "redefinir-senha";
    public const string Renovar = "renovar";
    public const string Pergunta = "pergunta";
    public const string Relatorio = "relatorio";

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
        PorPessoa(Pergunta, o => o.Pergunta);
        PorPessoa(Relatorio, o => o.Relatorio);

        void PorIp(string nome, Func<OpcoesLimites, int> limite) =>
            opcoes.AddPolicy(nome, http => Contar(
                http, http.Connection.RemoteIpAddress?.ToString() ?? "sem-ip", limite));

        // Sem ninguém autenticado, a resposta vai ser 401 de qualquer jeito.
        void PorPessoa(string nome, Func<OpcoesLimites, int> limite) =>
            opcoes.AddPolicy(nome, http =>
                http.User.FindFirst(Declaracoes.Usuario)?.Value is { } pessoa
                    ? Contar(http, pessoa, limite)
                    : RateLimitPartition.GetNoLimiter("sem-pessoa"));

        static RateLimitPartition<string> Contar(
            HttpContext http, string quem, Func<OpcoesLimites, int> limite)
        {
            var limites = http.RequestServices.GetRequiredService<IOptions<OpcoesLimites>>().Value;
            return RateLimitPartition.GetFixedWindowLimiter(quem, _ => PorMinuto(limite(limites)));
        }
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
