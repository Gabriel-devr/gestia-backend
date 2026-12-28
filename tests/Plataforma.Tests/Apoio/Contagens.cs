using Npgsql;

namespace Plataforma.Tests.Apoio;

/// <summary>Conta um período com SQL escrito à mão, sem passar pelo código da API.</summary>
public static class Contagens
{
    /// <summary>No formato de <c>numeros</c>, na ordem da resposta.</summary>
    public static async Task<string> LerAsync(
        BancoDeTeste banco, Guid equipe, DateTimeOffset inicio, DateTimeOffset fim, DateOnly hoje)
    {
        await using var conexao = await banco.ConectarAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT format(
                '{"decisoesPropostas":%s,"decisoesAprovadas":%s,"decisoesAguardando":%s,"acoes":%s,'
                || '"acoesConcluidas":%s,"acoesAtrasadas":%s,"documentosEnviados":%s}',
                d.todas, d.aprovadas, d.aguardando, a.todas, a.concluidas, a.atrasadas,
                (SELECT count(*) FROM "Documento"
                 WHERE "EquipeId" = $1 AND "CriadoEm" >= $2 AND "CriadoEm" < $3))
            FROM (SELECT count(*) AS todas,
                         count(*) FILTER (WHERE "Status" = 'Aprovada') AS aprovadas,
                         count(*) FILTER (WHERE "Status" = 'AguardandoAprovacao') AS aguardando
                  FROM "Decisao" WHERE "EquipeId" = $1 AND "CriadoEm" >= $2 AND "CriadoEm" < $3) d,
                 (SELECT count(*) AS todas,
                         count(*) FILTER (WHERE "Status" = 'Concluida') AS concluidas,
                         count(*) FILTER (WHERE "Status" IN ('Aberta', 'EmAndamento') AND "Prazo" < $4) AS atrasadas
                  FROM "Acao" WHERE "EquipeId" = $1 AND "CriadoEm" >= $2 AND "CriadoEm" < $3) a
            """,
            conexao);
        comando.Parameters.AddWithValue(equipe);
        comando.Parameters.AddWithValue(inicio.ToUniversalTime());
        comando.Parameters.AddWithValue(fim.ToUniversalTime());
        comando.Parameters.AddWithValue(hoje);
        return (string)(await comando.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }
}
