using Microsoft.EntityFrameworkCore;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Acesso;

/// <summary>
/// Marca um token como usado em um só comando, com a condição dentro dele. De dois pedidos
/// simultâneos com o mesmo token, só um recebe verdadeiro.
/// </summary>
public static class UsoDeTokens
{
    public static async Task<bool> UsarAsync(
        this IQueryable<TokenRedefinicaoSenha> tokens,
        string tokenHash,
        DateTimeOffset agora,
        CancellationToken cancelamento) =>
        await tokens
            .Where(t => t.TokenHash == tokenHash && t.UsadoEm == null && t.ExpiraEm > agora)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsadoEm, agora), cancelamento) == 1;

    public static async Task<bool> UsarAsync(
        this IQueryable<RefreshToken> tokens,
        string tokenHash,
        DateTimeOffset agora,
        CancellationToken cancelamento) =>
        await tokens
            .Where(t => t.TokenHash == tokenHash
                && t.UsadoEm == null
                && t.RevogadoEm == null
                && t.ExpiraEm > agora)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsadoEm, agora), cancelamento) == 1;

    /// <summary>Com a senha trocada, os links que a pessoa ainda não usou deixam de valer.</summary>
    public static Task EncerrarAbertosAsync(
        this IQueryable<TokenRedefinicaoSenha> tokens,
        Guid usuarioId,
        DateTimeOffset agora,
        CancellationToken cancelamento) =>
        tokens.Where(t => t.UsuarioId == usuarioId && t.UsadoEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsadoEm, agora), cancelamento);
}
