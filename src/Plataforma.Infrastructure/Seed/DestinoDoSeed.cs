using Npgsql;

namespace Plataforma.Infrastructure.Seed;

/// <summary>
/// Decide se o seed pode gravar no banco da conexão. Fora desta máquina, quem o roda precisa repetir
/// o destino: a conexão vem do <c>.env</c>, e é fácil esquecer para onde ela aponta.
/// </summary>
public static class DestinoDoSeed
{
    public const string Argumento = "--destino";

    private static readonly string[] HostsLocais = ["localhost", "127.0.0.1", "::1"];

    /// <summary>Devolve o motivo da recusa, sem usuário nem senha, ou nulo se pode gravar.</summary>
    /// <param name="confirmado">O destino repetido por quem roda. Nulo se não veio.</param>
    public static string? Recusar(string conexao, string? confirmado)
    {
        var dados = new NpgsqlConnectionStringBuilder(conexao);
        var destino = Descrever(dados);
        var liberado = confirmado is null
            ? EhLocal(dados.Host)
            : confirmado == destino;

        return liberado
            ? null
            : $"O destino é {destino}. Nada foi gravado. Se é esse mesmo, repita o comando com "
                + $"{Argumento} {destino}";
    }

    /// <summary>
    /// Um banco desta máquina com o armazenamento de verdade é comum em desenvolvimento, e o seed não pode
    /// mexer nos arquivos da demonstração por causa disso.
    /// </summary>
    public static bool PodeEnviarArquivos(string conexao, string enderecoDoArmazenamento) =>
        !EhLocal(new NpgsqlConnectionStringBuilder(conexao).Host)
        || EhLocal(new Uri(enderecoDoArmazenamento).Host.Trim('[', ']'));

    public static string Descrever(string conexao) =>
        Descrever(new NpgsqlConnectionStringBuilder(conexao));

    private static bool EhLocal(string? host) =>
        HostsLocais.Contains(host, StringComparer.OrdinalIgnoreCase);

    private static string Descrever(NpgsqlConnectionStringBuilder dados) =>
        $"{dados.Host}/{dados.Database}";
}
