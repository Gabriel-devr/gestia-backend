using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Plataforma.Tests.Apoio;

/// <summary>Conta as consultas que a API faz ao banco.</summary>
public sealed class ContadorDeComandos : DbCommandInterceptor
{
    public int Total { get; set; }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Total++;
        return ValueTask.FromResult(result);
    }
}
