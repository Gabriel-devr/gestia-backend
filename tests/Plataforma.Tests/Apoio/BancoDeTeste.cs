using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Plataforma.Application.Comum;
using Plataforma.Domain.Usuarios;
using Plataforma.Infrastructure;
using Plataforma.Infrastructure.Banco;

namespace Plataforma.Tests.Apoio;

/// <summary>
/// Acesso a um banco com os serviços e o papel da API. Como fixture, usa o banco comum da suíte.
/// </summary>
public sealed class BancoDeTeste(ServidorDeTeste servidor) : IAsyncLifetime
{
    private bool _exclusivo;
    private string? _nome;
    private ServiceProvider? _servicos;

    public string Conexao => ServidorDeTeste.ConexaoDaApi(_nome!);

    public string ConexaoDoDono => ServidorDeTeste.ConexaoDoDono(_nome!);

    /// <summary>Banco vazio, só para quem chama.</summary>
    public static async Task<BancoDeTeste> CriarExclusivoAsync(ServidorDeTeste servidor)
    {
        var banco = Exclusivo(servidor);
        await banco.InitializeAsync();
        return banco;
    }

    /// <summary>Igual a <see cref="CriarExclusivoAsync"/>, mas só cria o banco ao ser iniciado.</summary>
    public static BancoDeTeste Exclusivo(ServidorDeTeste servidor) => new(servidor) { _exclusivo = true };

    public async ValueTask InitializeAsync()
    {
        _nome ??= await (_exclusivo ? servidor.CriarBancoAsync() : servidor.BancoComumAsync());

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection([new("ConnectionStrings:Default", Conexao)])
            .Build();
        var servicos = new ServiceCollection();
        servicos.AddInfrastructure(config);
        servicos.Replace(ServiceDescriptor.Scoped<IUsuarioAtual, UsuarioDeTeste>());
        _servicos = servicos.BuildServiceProvider(validateScopes: true);
    }

    public async ValueTask DisposeAsync()
    {
        if (_servicos is not null)
        {
            await _servicos.DisposeAsync();
        }
    }

    /// <summary>Um escopo, como o de um pedido. Sem empresa, nada é lido.</summary>
    public Escopo Abrir(Guid? empresa = null, Guid? usuario = null)
    {
        var escopo = _servicos!.CreateAsyncScope();
        if (empresa is { } id)
        {
            escopo.ServiceProvider.GetRequiredService<IContextoOrganizacao>().Definir(id);
        }

        ((UsuarioDeTeste)escopo.ServiceProvider.GetRequiredService<IUsuarioAtual>()).Id = usuario;
        return new Escopo(escopo);
    }

    /// <summary>Grava as entidades em um escopo próprio.</summary>
    public async Task GravarAsync(params object[] entidades)
    {
        await using var escopo = Abrir();
        escopo.Banco.AddRange(entidades);
        await escopo.Banco.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Igual a <see cref="GravarAsync"/>, no escopo de uma empresa.</summary>
    public async Task GravarComEmpresaAsync(Guid empresa, params object[] entidades)
    {
        await using var escopo = Abrir(empresa);
        escopo.Banco.AddRange(entidades);
        await escopo.Banco.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    public async Task<NpgsqlConnection> ConectarAsync(bool comoDono = false)
    {
        var conexao = new NpgsqlConnection(comoDono ? ConexaoDoDono : Conexao);
        await conexao.OpenAsync(TestContext.Current.CancellationToken);
        return conexao;
    }

    /// <summary>
    /// Espera a conexão ficar parada em uma trava, o que prova que os dois pedidos se cruzaram.
    /// </summary>
    public async Task EsperarBloqueioAsync(int processo)
    {
        await using var conexao = await ConectarAsync(comoDono: true);
        await using var comando = new NpgsqlCommand(
            "SELECT cardinality(pg_blocking_pids($1)) > 0", conexao);
        comando.Parameters.Add(new() { Value = processo });
        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        prazo.CancelAfter(TimeSpan.FromSeconds(10));
        while (!(bool)(await comando.ExecuteScalarAsync(prazo.Token))!)
        {
            await Task.Delay(10, prazo.Token);
        }
    }

    /// <summary>
    /// Espera haver tantas conexões paradas por causa da informada, contando quem está na fila atrás de
    /// outra parada.
    /// </summary>
    public async Task EsperarParadosPorAsync(int processo, int quantos)
    {
        await using var conexao = await ConectarAsync(comoDono: true);
        await using var comando = new NpgsqlCommand(
            """
            WITH RECURSIVE parados(pid) AS (
              SELECT $1::int
              UNION
              SELECT a.pid FROM pg_stat_activity a
              JOIN parados p ON p.pid = ANY(pg_blocking_pids(a.pid)))
            SELECT count(*) - 1 >= $2 FROM parados
            """,
            conexao);
        comando.Parameters.Add(new() { Value = processo });
        comando.Parameters.Add(new() { Value = (long)quantos });
        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        prazo.CancelAfter(TimeSpan.FromSeconds(10));
        while (!(bool)(await comando.ExecuteScalarAsync(prazo.Token))!)
        {
            await Task.Delay(10, prazo.Token);
        }
    }

    public sealed class Escopo(AsyncServiceScope escopo) : IAsyncDisposable
    {
        public PlataformaDbContext Banco { get; } =
            escopo.ServiceProvider.GetRequiredService<PlataformaDbContext>();

        /// <summary>Mantém uma conexão só até o fim do escopo e devolve o processo dela no banco.</summary>
        public async Task<int> FixarConexaoAsync()
        {
            await Banco.Database.OpenConnectionAsync(TestContext.Current.CancellationToken);
            return ((NpgsqlConnection)Banco.Database.GetDbConnection()).ProcessID;
        }

        public ValueTask DisposeAsync() => escopo.DisposeAsync();
    }

    private sealed class UsuarioDeTeste : IUsuarioAtual
    {
        public Guid? Id { get; set; }

        public PapelSistema? Papel => null;

        public Guid? OrganizacaoId => null;
    }
}
