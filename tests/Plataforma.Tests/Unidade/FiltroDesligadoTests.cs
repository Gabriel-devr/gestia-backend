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
        var raiz = Path.Combine(RaizDoRepositorio(), "src");

        var usos = Directory.EnumerateFiles(raiz, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Contains("obj"))
            .Select(f => (
                Arquivo: Path.GetRelativePath(raiz, f).Replace('\\', '/'),
                Usos: File.ReadAllText(f).Split("IgnoreQueryFilters(").Length - 1))
            .Where(u => u.Usos > 0)
            .OrderBy(u => u.Arquivo, StringComparer.Ordinal);

        Assert.Equal(
            [
                // Quem é o dono da plataforma não tem empresa.
                ("Plataforma.Application/Acesso/ConsultarUsuarioAtual.cs", 1),
                // Unicidade de CNPJ, que vale para a plataforma inteira.
                ("Plataforma.Application/Acesso/CriarEmpresa.cs", 1),
                // Antes de haver sessão.
                ("Plataforma.Application/Acesso/Entrar.cs", 1),
                ("Plataforma.Application/Acesso/PedirNovaSenha.cs", 1),
                ("Plataforma.Application/Acesso/RedefinirSenha.cs", 2),
                ("Plataforma.Application/Acesso/RenovarSessao.cs", 2),
                ("Plataforma.Application/Acesso/Sair.cs", 1),
                ("Plataforma.Application/Acesso/Sessoes.cs", 1),
                // A conferência que decide se há sessão.
                ("Plataforma.Application/Acesso/SituacaoDaSessao.cs", 1),
                // Unicidade de e-mail, que também vale para a plataforma inteira.
                ("Plataforma.Application/Banco/Repeticoes.cs", 1),
                // Dados de demonstração de várias empresas.
                ("Plataforma.Infrastructure/Seed/Semeador.cs", 2),
            ],
            usos);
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
