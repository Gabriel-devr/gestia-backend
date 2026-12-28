using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;

namespace Plataforma.Application.Acesso;

/// <summary>Apaga os tokens de renovação vencidos há dias, que já não servem nem para acusar reuso.</summary>
public sealed class LimparSessoes(IBanco banco, IRelogio relogio)
{
    public static readonly TimeSpan Guarda = TimeSpan.FromDays(7);

    /// <summary>De todas as empresas. Devolve quantos apagou.</summary>
    public Task<int> ExecutarAsync(CancellationToken cancelamento)
    {
        var limite = relogio.Agora - Guarda;
        return banco.RefreshTokens.IgnoreQueryFilters([Filtros.Organizacao])
            .Where(t => t.ExpiraEm < limite)
            .ExecuteDeleteAsync(cancelamento);
    }
}
