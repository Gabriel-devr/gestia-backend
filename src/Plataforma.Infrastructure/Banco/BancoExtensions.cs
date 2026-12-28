using Microsoft.EntityFrameworkCore;

namespace Plataforma.Infrastructure.Banco;

public static class BancoExtensions
{
    /// <summary>
    /// Mesma ligação para a API, as migrations e o seed. O histórico de migrations fica junto das
    /// tabelas, e não no schema <c>public</c>.
    /// </summary>
    public static DbContextOptionsBuilder UsarPostgres(
        this DbContextOptionsBuilder opcoes, string conexao) =>
        opcoes.UseNpgsql(conexao, n => n
            .MigrationsHistoryTable("__EFMigrationsHistory", PlataformaDbContext.Esquema)
            .UseVector());
}
