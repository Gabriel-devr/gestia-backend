using Npgsql;
using Plataforma.Domain.Equipes;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Banco;

/// <summary>O que o banco recusa mesmo quando a gravação não passa pela aplicação.</summary>
public sealed class RegrasDoBancoTests(BancoDeTeste banco) : IClassFixture<BancoDeTeste>
{
    [Theory]
    [InlineData("Organizacao", "\"Cnpj\" = '12.345.678/001'", "CK_Organizacao_Cnpj")]
    [InlineData("Organizacao", "\"Cnpj\" = '12abc34501de35'", "CK_Organizacao_Cnpj")]
    [InlineData("Organizacao", "\"Status\" = 'ativa'", "CK_Organizacao_Status")]
    [InlineData("Usuario", "\"PapelSistema\" = 'Dono'", "CK_Usuario_PapelSistema")]
    [InlineData("Usuario", "\"PapelSistema\" = 'SuperAdmin'", "CK_Usuario_OrganizacaoId")]
    [InlineData("Usuario", "\"OrganizacaoId\" = NULL", "CK_Usuario_OrganizacaoId")]
    [InlineData("MembroEquipe", "\"Papel\" = 'Visitante'", "CK_MembroEquipe_Papel")]
    public async Task Valor_fora_da_regra_e_recusado(
        string tabela, string mudanca, string regra)
    {
        var condicao = await GravarUmDeCadaAsync(tabela);

        await ErrosDoBanco.ConferirRecusaAsync(
            () => ExecutarAsync($"UPDATE \"{tabela}\" SET {mudanca} WHERE {condicao}"),
            PostgresErrorCodes.CheckViolation, regra);
    }

    [Fact]
    public async Task Acao_desconhecida_nao_entra_no_log() =>
        await ErrosDoBanco.ConferirRecusaAsync(
            () => ExecutarAsync(
                """
                INSERT INTO "LogAuditoria" ("Id", "Acao", "Entidade", "EntidadeId", "Dados", "CriadoEm")
                VALUES (gen_random_uuid(), 'Apagou', 'Equipe', gen_random_uuid(), '{}', now())
                """),
            PostgresErrorCodes.CheckViolation, "CK_LogAuditoria_Acao");

    [Theory]
    [InlineData("Organizacao")]
    [InlineData("Equipe")]
    [InlineData("Usuario")]
    public async Task Linha_em_uso_nao_pode_ser_apagada(string tabela)
    {
        var condicao = await GravarUmDeCadaAsync(tabela);

        await ErrosDoBanco.ConferirRecusaAsync(
            () => ExecutarAsync($"DELETE FROM \"{tabela}\" WHERE {condicao}"),
            PostgresErrorCodes.ForeignKeyViolation);
    }

    /// <summary>Devolve a condição que acha, na tabela, a linha gravada aqui.</summary>
    private async Task<string> GravarUmDeCadaAsync(string tabela)
    {
        var empresa = Exemplos.Empresa();
        var (equipe, pessoa) = (Exemplos.Equipe(empresa), Exemplos.Pessoa(empresa));
        await banco.GravarAsync(
            empresa, equipe, pessoa,
            new MembroEquipe(equipe.Id, pessoa.Id, PapelEquipe.Diretor, Exemplos.Agora));

        return tabela switch
        {
            "Organizacao" => $"\"Id\" = '{empresa.Id}'",
            "Equipe" => $"\"Id\" = '{equipe.Id}'",
            "Usuario" => $"\"Id\" = '{pessoa.Id}'",
            "MembroEquipe" => $"\"EquipeId\" = '{equipe.Id}'",
            _ => throw new ArgumentOutOfRangeException(nameof(tabela), tabela, null),
        };
    }

    private async Task ExecutarAsync(string sql)
    {
        await using var conexao = await banco.ConectarAsync();
        await using var comando = new NpgsqlCommand(sql, conexao);
        await comando.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
