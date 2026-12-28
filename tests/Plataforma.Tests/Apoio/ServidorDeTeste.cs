using DotNetEnv;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Plataforma.Infrastructure.Banco;
using Plataforma.Tests.Apoio;

[assembly: AssemblyFixture(typeof(ServidorDeTeste))]

namespace Plataforma.Tests.Apoio;

/// <summary>
/// PostgreSQL usado pela suíte. O primeiro teste que precisa dele prepara um banco modelo, com o
/// script de papéis e as migrations. Dele saem um banco comum, que as classes dividem em paralelo, e
/// cópias para os poucos testes que precisam de um banco só deles.
/// </summary>
public sealed class ServidorDeTeste : IAsyncDisposable
{
    private const string Variavel = "ConnectionStrings__Testes";

    private static readonly Lazy<string> Conexao = new(LerConexao);

    private readonly string _prefixo = $"gestia_teste_{Guid.NewGuid():N}";
    private readonly Lazy<Task<string>> _modelo;
    private readonly Lazy<Task<string>> _comum;
    private int _criados;

    public ServidorDeTeste()
    {
        _modelo = new(PrepararModeloAsync);
        _comum = new(CriarBancoAsync);
    }

    public static string ScriptDePapeis =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "papeis.sql"));

    /// <summary>
    /// Criar um banco custa segundos em algumas máquinas. Quem usa o comum grava as próprias empresas e
    /// não supõe que a tabela esteja vazia.
    /// </summary>
    public Task<string> BancoComumAsync() => _comum.Value;

    /// <summary>Banco novo, já com as tabelas e sem linhas.</summary>
    public async Task<string> CriarBancoAsync() => await CriarAsync(await _modelo.Value);

    /// <summary>Banco sem schema nem tabelas.</summary>
    public Task<string> CriarBancoVazioAsync() => CriarAsync("template0");

    public Task ApagarAsync(string nome) =>
        ExecutarNoServidorAsync($"DROP DATABASE IF EXISTS \"{nome}\" WITH (FORCE)");

    /// <summary>Apaga tudo o que esta execução criou, mesmo que um teste tenha falhado antes.</summary>
    public async ValueTask DisposeAsync()
    {
        if (!_modelo.IsValueCreated && _criados == 0)
        {
            return;
        }

        foreach (var nome in await ListarCriadosAsync())
        {
            await ApagarAsync(nome);
        }
    }

    /// <summary>
    /// Conexão de quem aplica as migrations. Sem pool, porque o banco modelo não pode ter conexões
    /// abertas quando é copiado.
    /// </summary>
    public static string ConexaoDoDono(string banco) =>
        new NpgsqlConnectionStringBuilder(Conexao.Value) { Database = banco, Pooling = false }
            .ConnectionString;

    /// <summary>Conexão da API, com o papel e as permissões de produção.</summary>
    public static string ConexaoDaApi(string banco) =>
        new NpgsqlConnectionStringBuilder(Conexao.Value)
        {
            Database = banco,
            Options = "-c role=gestia_app -c search_path=gestia,extensions",
        }.ConnectionString;

    private async Task<string> PrepararModeloAsync()
    {
        var nome = await CriarBancoVazioAsync();
        await using var banco = FabricaDeMigrations.Criar(ConexaoDoDono(nome));
        await banco.Database.ExecuteSqlRawAsync(ScriptDePapeis);
        await banco.Database.MigrateAsync();
        return nome;
    }

    private async Task<string> CriarAsync(string modelo)
    {
        var nome = $"{_prefixo}_{Interlocked.Increment(ref _criados)}";
        await ExecutarNoServidorAsync(
            $"CREATE DATABASE \"{nome}\" TEMPLATE \"{modelo}\" ENCODING 'UTF8'");
        return nome;
    }

    private async Task<List<string>> ListarCriadosAsync()
    {
        await using var conexao = await ConectarAoServidorAsync();
        await using var comando = new NpgsqlCommand(
            "SELECT datname FROM pg_database WHERE starts_with(datname, $1)", conexao);
        comando.Parameters.Add(new() { Value = _prefixo });
        await using var leitor = await comando.ExecuteReaderAsync();
        var nomes = new List<string>();
        while (await leitor.ReadAsync())
        {
            nomes.Add(leitor.GetString(0));
        }

        return nomes;
    }

    private static async Task ExecutarNoServidorAsync(string sql)
    {
        await using var conexao = await ConectarAoServidorAsync();
        // Criar e apagar um banco espera o disco, e com a suíte em paralelo isso passa dos 30 s do padrão.
        await using var comando = new NpgsqlCommand(sql, conexao) { CommandTimeout = 180 };
        await comando.ExecuteNonQueryAsync();
    }

    private static async Task<NpgsqlConnection> ConectarAoServidorAsync()
    {
        var conexao = new NpgsqlConnection(
            new NpgsqlConnectionStringBuilder(Conexao.Value) { Pooling = false }.ConnectionString);
        await conexao.OpenAsync();
        return conexao;
    }

    /// <summary>
    /// Lê só esta variável do <c>.env</c>, sem copiar o arquivo para o ambiente: nenhum teste pode
    /// alcançar o banco real de quem os roda.
    /// </summary>
    private static string LerConexao()
    {
        var valor = Environment.GetEnvironmentVariable(Variavel);
        if (string.IsNullOrWhiteSpace(valor))
        {
            valor = Env.NoEnvVars().TraversePath()
                .Load(Path.Combine(AppContext.BaseDirectory, ".env"))
                .LastOrDefault(v => v.Key == Variavel).Value;
        }

        return !string.IsNullOrWhiteSpace(valor)
            ? valor
            : throw new InvalidOperationException(
                $"Defina {Variavel} no ambiente ou no .env da raiz. O README explica como.");
    }
}
