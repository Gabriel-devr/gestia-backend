using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Plataforma.Application.Comum;
using Plataforma.Infrastructure.Configuracao;

namespace Plataforma.Infrastructure.Banco;

/// <summary>
/// Contexto usado pelo <c>dotnet ef</c>, com a conexão do dono das tabelas. A API não a conhece.
/// </summary>
public sealed class FabricaDeMigrations : IDesignTimeDbContextFactory<PlataformaDbContext>
{
    public const string Variavel = "ConnectionStrings__Migracoes";

    public PlataformaDbContext CreateDbContext(string[] args)
    {
        ArquivoEnv.Carregar(Path.Combine(Directory.GetCurrentDirectory(), ".env"));
        var conexao = Environment.GetEnvironmentVariable(Variavel);
        if (string.IsNullOrWhiteSpace(conexao))
        {
            throw new InvalidOperationException(
                $"Defina {Variavel} no ambiente ou no .env da raiz.");
        }

        return Criar(conexao);
    }

    /// <summary>Sem auditoria: serve às migrations e ao seed, que rodam sem ninguém autenticado.</summary>
    public static PlataformaDbContext Criar(string conexao)
    {
        var opcoes = new DbContextOptionsBuilder<PlataformaDbContext>();
        opcoes.UsarPostgres(conexao);
        return new PlataformaDbContext(opcoes.Options, new ContextoOrganizacao());
    }
}
