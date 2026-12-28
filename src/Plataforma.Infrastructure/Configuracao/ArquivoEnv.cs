using DotNetEnv;

namespace Plataforma.Infrastructure.Configuracao;

/// <summary>Copia o <c>.env</c> para as variáveis de ambiente do processo, só na máquina local.</summary>
public static class ArquivoEnv
{
    private static readonly string[] AmbientesLocais = ["Development", "Demonstracao"];

    public static void CarregarSeLocal() => CarregarSeLocal(
        Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),
        Path.Combine(Directory.GetCurrentDirectory(), ".env"));

    /// <summary>Sem ambiente informado, o ASP.NET Core assume produção, e nada é lido.</summary>
    public static void CarregarSeLocal(string? ambiente, string caminho)
    {
        if (AmbientesLocais.Contains(ambiente, StringComparer.OrdinalIgnoreCase))
        {
            Carregar(caminho);
        }
    }

    /// <summary>
    /// Procura o arquivo na pasta indicada e nas de cima. Variável que já existe no ambiente não é
    /// trocada.
    /// </summary>
    public static void Carregar(string caminho) => Env.NoClobber().TraversePath().Load(caminho);
}
