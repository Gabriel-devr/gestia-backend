namespace Plataforma.Tests.Unidade;

public sealed class FiltroDesligadoTests
{
    /// <summary>
    /// Desligar o filtro por empresa só se justifica antes de haver empresa ou para olhar todas. Uso
    /// novo reprova aqui, para ser discutido antes de entrar.
    /// </summary>
    [Fact]
    public void Filtro_por_empresa_so_e_desligado_nos_lugares_conhecidos()
    {
        Assert.Equal(
            [
                // Quem é o dono da plataforma não tem empresa.
                ("Plataforma.Application/Acesso/ConsultarUsuarioAtual.cs", 1),
                // Unicidade de CNPJ, que vale para a plataforma inteira.
                ("Plataforma.Application/Acesso/CriarEmpresa.cs", 1),
                // Antes de haver sessão.
                ("Plataforma.Application/Acesso/Entrar.cs", 1),
                // Limpeza de tokens vencidos, de todas as empresas.
                ("Plataforma.Application/Acesso/LimparSessoes.cs", 1),
                ("Plataforma.Application/Acesso/PedirNovaSenha.cs", 1),
                ("Plataforma.Application/Acesso/RedefinirSenha.cs", 2),
                ("Plataforma.Application/Acesso/RenovarSessao.cs", 2),
                ("Plataforma.Application/Acesso/Sair.cs", 1),
                ("Plataforma.Application/Acesso/Sessoes.cs", 1),
                // A conferência que decide se há sessão.
                ("Plataforma.Application/Acesso/SituacaoDaSessao.cs", 1),
                // Unicidade de e-mail, que também vale para a plataforma inteira.
                ("Plataforma.Application/Banco/Repeticoes.cs", 1),
                // O dono da plataforma vê o cadastro e os contadores de todas as empresas.
                ("Plataforma.Application/Empresas/ConsultarEmpresas.cs", 1),
                // Fila de indexação, uma só para todas as empresas.
                ("Plataforma.Infrastructure/Indexacao/FilaDeIndexacao.cs", 1),
                // Dados de demonstração de várias empresas.
                ("Plataforma.Infrastructure/Seed/Semeador.cs", 4),
            ],
            Contar("IgnoreQueryFilters("));
    }

    /// <summary>SQL escrito à mão não passa pelo filtro, e por isso também tem lugar certo.</summary>
    [Fact]
    public void Sql_escrito_a_mao_so_existe_nos_lugares_conhecidos()
    {
        Assert.Equal(
            [
                // Travas por id. A dos documentos repete a empresa no comando.
                ("Plataforma.Infrastructure/Banco/PlataformaDbContext.cs", 4),
                // O worker pega o próximo documento de qualquer empresa e só então define a do escopo.
                ("Plataforma.Infrastructure/Indexacao/FilaDeIndexacao.cs", 1),
            ],
            Contar("Database.ExecuteSql", "Database.SqlQuery", "FromSql", "CreateCommand("));
    }

    private static IEnumerable<(string Arquivo, int Usos)> Contar(params string[] chamadas)
    {
        var raiz = Path.Combine(RaizDoRepositorio(), "src");
        return Directory.EnumerateFiles(raiz, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Contains("obj"))
            .Select(f => (Arquivo: f, Texto: File.ReadAllText(f)))
            .Select(f => (
                Arquivo: Path.GetRelativePath(raiz, f.Arquivo).Replace('\\', '/'),
                Usos: chamadas.Sum(c => f.Texto.Split(c).Length - 1)))
            .Where(u => u.Usos > 0)
            .OrderBy(u => u.Arquivo, StringComparer.Ordinal);
    }

    private static string RaizDoRepositorio()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(pasta.FullName, "Plataforma.slnx")))
        {
            pasta = pasta.Parent!;
        }

        return pasta.FullName;
    }
}
