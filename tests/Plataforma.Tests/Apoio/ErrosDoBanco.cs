using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Plataforma.Tests.Apoio;

public static class ErrosDoBanco
{
    /// <summary>Confere que o banco recusou a gravação, e por qual índice ou regra.</summary>
    public static async Task ConferirRecusaAsync(
        Func<Task> gravar, string codigo, string? restricao = null)
    {
        var erro = await Record.ExceptionAsync(gravar);
        var recusa = Assert.IsType<PostgresException>(
            erro is DbUpdateException ? erro.InnerException : erro);
        Assert.Equal(codigo, recusa.SqlState);
        if (restricao is not null)
        {
            Assert.Equal(restricao, recusa.ConstraintName);
        }
    }
}
