using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;

namespace Plataforma.Application.Acesso;

/// <summary>Encerra a sessão do cookie e a do token de acesso, que costumam ser a mesma.</summary>
public sealed class Sair(IBanco banco, Sessoes sessoes)
{
    /// <param name="token">Token de renovação, se veio.</param>
    /// <param name="sessaoId">Sessão do token de acesso, se veio um válido.</param>
    public async Task ExecutarAsync(string? token, Guid? sessaoId, CancellationToken cancelamento)
    {
        if (sessaoId is { } doAcesso)
        {
            await sessoes.EncerrarAsync(doAcesso, cancelamento);
        }

        if (string.IsNullOrEmpty(token))
        {
            return;
        }

        var resumo = TokenOpaco.Resumir(token);
        var doCookie = await banco.RefreshTokens.IgnoreQueryFilters([Filtros.Organizacao])
            .Where(t => t.TokenHash == resumo)
            .Select(t => (Guid?)t.FamiliaId)
            .SingleOrDefaultAsync(cancelamento);
        if (doCookie is { } id && id != sessaoId)
        {
            await sessoes.EncerrarAsync(id, cancelamento);
        }
    }
}
