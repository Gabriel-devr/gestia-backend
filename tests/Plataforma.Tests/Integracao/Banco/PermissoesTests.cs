using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pgvector;
using Pgvector.EntityFrameworkCore;
using Plataforma.Domain.Documentos;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Banco;

/// <summary>O papel da API lê e grava linhas, mas não muda tabelas nem o log.</summary>
public sealed class PermissoesTests(BancoDeTeste banco) : IClassFixture<BancoDeTeste>
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Testes_usam_o_papel_da_API_mesmo_com_a_conexao_reaproveitada()
    {
        for (var vez = 0; vez < 2; vez++)
        {
            await using var conexao = await banco.ConectarAsync();
            Assert.Equal("gestia_app", await LerAsync(conexao, "SELECT current_user::text"));
        }
    }

    [Theory]
    [InlineData("UPDATE gestia.\"LogAuditoria\" SET \"Dados\" = '{}'")]
    [InlineData("DELETE FROM gestia.\"LogAuditoria\"")]
    [InlineData("TRUNCATE gestia.\"LogAuditoria\"")]
    [InlineData("SELECT * FROM gestia.\"__EFMigrationsHistory\"")]
    [InlineData("CREATE TABLE gestia.\"Nova\" (id integer)")]
    [InlineData("CREATE TABLE public.\"Nova\" (id integer)")]
    [InlineData("ALTER TABLE gestia.\"Usuario\" ADD COLUMN nova integer")]
    [InlineData("DROP TABLE gestia.\"Usuario\"")]
    [InlineData("CREATE SCHEMA novo")]
    public async Task Papel_da_API_nao_pode(string sql)
    {
        await using var conexao = await banco.ConectarAsync();

        await ErrosDoBanco.ConferirRecusaAsync(
            () => ExecutarAsync(conexao, sql), PostgresErrorCodes.InsufficientPrivilege);
    }

    [Fact]
    public async Task Papel_da_API_le_e_grava_nas_demais_tabelas()
    {
        await using var conexao = await banco.ConectarAsync();

        var semAcesso = await LerAsync(
            conexao,
            """
            SELECT coalesce(string_agg(relname || ' ' || permissao, ', '), '')
            FROM pg_class, unnest(ARRAY['SELECT', 'INSERT', 'UPDATE', 'DELETE']) AS permissao
            WHERE relnamespace = 'gestia'::regnamespace AND relkind = 'r'
              AND relname NOT IN ('LogAuditoria', '__EFMigrationsHistory')
              AND NOT has_table_privilege('gestia_app', oid, permissao)
            """);

        Assert.Equal("", semAcesso);
    }

    [Fact]
    public async Task Papel_da_API_busca_pelo_vetor_mais_proximo()
    {
        var empresa = Exemplos.Empresa();
        var (equipe, pessoa) = (Exemplos.Equipe(empresa), Exemplos.Pessoa(empresa));
        var documento = Exemplos.Documento(equipe, pessoa);
        var (perto, longe) = (Exemplos.Vetor(1), Exemplos.Vetor(2));
        await banco.GravarAsync(
            empresa, equipe, pessoa, documento,
            new BlocoBusca(documento, 1, 1, "longe", longe, 1, Exemplos.Agora),
            new BlocoBusca(documento, 2, 2, "perto", perto, 1, Exemplos.Agora));
        await using var escopo = banco.Abrir(empresa.Id);

        // A coluna é float[] no domínio, e o operador de distância é do tipo do banco.
        var achados = await escopo.Banco.BlocosBusca
            .OrderBy(b => ((Vector)(object)b.Embedding).CosineDistance(new Vector(perto)))
            .Select(b => new { b.Conteudo, b.Embedding })
            .ToListAsync(Cancelamento);

        Assert.Equal(["perto", "longe"], achados.Select(a => a.Conteudo));
        Assert.Equal(perto, achados[0].Embedding);
    }

    [Fact]
    public async Task Toda_tabela_pertence_a_quem_migrou_e_fica_no_schema_proprio()
    {
        await using var conexao = await banco.ConectarAsync(comoDono: true);

        var deOutros = await LerAsync(
            conexao,
            """
            SELECT count(*)::text FROM pg_tables
            WHERE schemaname = 'gestia' AND tableowner <> current_user
               OR schemaname = 'public'
            """);

        Assert.Equal("0", deOutros);
    }

    [Fact]
    public async Task Rodar_o_script_de_novo_nao_libera_o_log()
    {
        await using (var dono = await banco.ConectarAsync(comoDono: true))
        {
            await ExecutarAsync(dono, ServidorDeTeste.ScriptDePapeis);
        }

        await using var conexao = await banco.ConectarAsync();
        await ErrosDoBanco.ConferirRecusaAsync(
            () => ExecutarAsync(conexao, "DELETE FROM gestia.\"LogAuditoria\""),
            PostgresErrorCodes.InsufficientPrivilege);
    }

    private static async Task ExecutarAsync(NpgsqlConnection conexao, string sql)
    {
        await using var comando = new NpgsqlCommand(sql, conexao);
        await comando.ExecuteNonQueryAsync(Cancelamento);
    }

    private static async Task<string?> LerAsync(NpgsqlConnection conexao, string sql)
    {
        await using var comando = new NpgsqlCommand(sql, conexao);
        return (string?)await comando.ExecuteScalarAsync(Cancelamento);
    }
}
