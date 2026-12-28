using Npgsql;
using Plataforma.Domain.Consultas;
using Plataforma.Domain.Documentos;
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
    [InlineData("Documento", "\"Tipo\" = 'Carta'", "CK_Documento_Tipo")]
    [InlineData("Documento", "\"Status\" = 'Vencido'", "CK_Documento_Status")]
    [InlineData(
        "Documento", "\"StatusIndexacao\" = 'Parado', \"IndexadoEm\" = NULL",
        "CK_Documento_StatusIndexacao")]
    [InlineData("Documento", "\"TamanhoBytes\" = 0", "CK_Documento_TamanhoBytes")]
    [InlineData("Documento", "\"TamanhoBytes\" = 20971521", "CK_Documento_TamanhoBytes")]
    [InlineData("Documento", "\"TotalPaginas\" = NULL", "CK_Documento_TotalPaginas")]
    [InlineData("Documento", "\"TotalPaginas\" = 0", "CK_Documento_TotalPaginas")]
    [InlineData("Documento", "\"ErroIndexacao\" = 'Falhou'", "CK_Documento_ErroIndexacao")]
    [InlineData("Documento", "\"IndexadoEm\" = NULL", "CK_Documento_IndexadoEm")]
    [InlineData("Documento", "\"IndexarAPartirDe\" = now()", "CK_Documento_IndexarAPartirDe")]
    [InlineData("TrechoDocumento", "\"Pagina\" = 0", "CK_TrechoDocumento_Pagina")]
    [InlineData("Decisao", "\"Status\" = 'Pendente'", "CK_Decisao_Status")]
    [InlineData("Decisao", "\"Status\" = 'Aprovada', \"AvaliadaEm\" = now()", "CK_Decisao_AvaliadaPorId")]
    [InlineData("Decisao", "\"AvaliadaEm\" = now()", "CK_Decisao_AvaliadaEm")]
    [InlineData(
        "Decisao",
        "\"Status\" = 'Aprovada', \"AvaliadaEm\" = now(), \"AvaliadaPorId\" = \"PropostaPorId\"",
        "CK_Decisao_PropostaPorId")]
    [InlineData(
        "Decisao",
        "\"Status\" = 'Rejeitada', \"AvaliadaEm\" = now(), \"AvaliadaPorId\" = gen_random_uuid()",
        "CK_Decisao_ComentarioAvaliacao")]
    [InlineData("Acao", "\"Status\" = 'Parada'", "CK_Acao_Status")]
    [InlineData("Acao", "\"Status\" = 'Concluida'", "CK_Acao_ConcluidaEm")]
    [InlineData("Acao", "\"ConcluidaEm\" = now()", "CK_Acao_ConcluidaEm")]
    [InlineData("Relatorio", "\"Tipo\" = 'Anual'", "CK_Relatorio_Tipo")]
    [InlineData("Relatorio", "\"PeriodoFim\" = \"PeriodoInicio\" - 1", "CK_Relatorio_PeriodoFim")]
    [InlineData("BlocoBusca", "\"OrdemFinal\" = 0", "CK_BlocoBusca_OrdemFinal")]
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

    [Theory]
    [InlineData("TrechoDocumento", "FK_TrechoDocumento_Documento_DocumentoId_EquipeId")]
    [InlineData("BlocoBusca", "FK_BlocoBusca_Documento_DocumentoId_EquipeId")]
    [InlineData("PerguntaSugerida", "FK_PerguntaSugerida_Documento_DocumentoId_EquipeId")]
    public async Task Parte_do_documento_e_sempre_da_equipe_dele(string tabela, string regra)
    {
        var condicao = await GravarUmDeCadaAsync(tabela);

        await ErrosDoBanco.ConferirRecusaAsync(
            () => ExecutarAsync(
                $"UPDATE \"{tabela}\" SET \"EquipeId\" = gen_random_uuid() WHERE {condicao}"),
            PostgresErrorCodes.ForeignKeyViolation, regra);
    }

    [Fact]
    public async Task Decisao_acao_e_relatorio_nao_usam_o_que_e_de_outra_equipe()
    {
        var empresa = Exemplos.Empresa();
        var pessoa = Exemplos.Pessoa(empresa);
        var (uma, outra) = (Exemplos.Equipe(empresa, "Uma"), Exemplos.Equipe(empresa, "Outra"));
        var (documento, segundo) = (Exemplos.Documento(uma, pessoa), Exemplos.Documento(uma, pessoa));
        var doOutro = Exemplos.Documento(outra, pessoa);
        var trecho = new TrechoDocumento(documento, 1, 1, null, "Texto", false, Exemplos.Agora);
        var alheio = new TrechoDocumento(doOutro, 1, 1, null, "Texto", false, Exemplos.Agora);
        var pergunta = new Consulta(outra.Id, pessoa.Id, "Pergunta?", "Texto", [], Exemplos.Agora);
        var decisao = Exemplos.Decisao(uma.Id, pessoa.Id, fontes: trecho);
        var alheia = Exemplos.Decisao(outra.Id, pessoa.Id);
        var acao = Exemplos.Acao(uma.Id, pessoa.Id, pessoa.Id, decisaoId: decisao.Id);
        var relatorio = Exemplos.Relatorio(uma.Id, pessoa.Id, fontes: trecho);
        await banco.GravarAsync(empresa, pessoa, uma, outra);
        await banco.GravarComEmpresaAsync(
            empresa.Id, documento, segundo, doOutro, trecho, alheio, pergunta, decisao,
            alheia, acao, relatorio);

        await RecusarAsync(
            $"UPDATE \"FonteDecisao\" SET \"TrechoId\" = '{alheio.Id}' WHERE \"DecisaoId\" = '{decisao.Id}'",
            "FK_FonteDecisao_TrechoDocumento_TrechoId_DocumentoId_EquipeId");
        await RecusarAsync(
            $"UPDATE \"FonteDecisao\" SET \"DocumentoId\" = '{segundo.Id}' WHERE \"DecisaoId\" = '{decisao.Id}'",
            "FK_FonteDecisao_TrechoDocumento_TrechoId_DocumentoId_EquipeId");
        await RecusarAsync(
            $"UPDATE \"Decisao\" SET \"ConsultaOrigemId\" = '{pergunta.Id}' WHERE \"Id\" = '{decisao.Id}'",
            "FK_Decisao_Consulta_ConsultaOrigemId_EquipeId");
        await RecusarAsync(
            $"UPDATE \"Acao\" SET \"DecisaoId\" = '{alheia.Id}' WHERE \"Id\" = '{acao.Id}'",
            "FK_Acao_Decisao_DecisaoId_EquipeId");
        await RecusarAsync(
            $"UPDATE \"RelatorioFonte\" SET \"TrechoId\" = '{alheio.Id}' WHERE \"RelatorioId\" = '{relatorio.Id}'",
            "FK_RelatorioFonte_TrechoDocumento_TrechoId_EquipeId");

        Task RecusarAsync(string sql, string regra) => ErrosDoBanco.ConferirRecusaAsync(
            () => ExecutarAsync(sql), PostgresErrorCodes.ForeignKeyViolation, regra);
    }

    [Fact]
    public async Task Documento_nao_substitui_o_de_outra_equipe()
    {
        var empresa = Exemplos.Empresa();
        var pessoa = Exemplos.Pessoa(empresa);
        var (uma, outra) = (Exemplos.Equipe(empresa, "Uma"), Exemplos.Equipe(empresa, "Outra"));
        var (novo, alheio) = (Exemplos.Documento(uma, pessoa), Exemplos.Documento(outra, pessoa));
        await banco.GravarAsync(empresa, pessoa, uma, outra, novo, alheio);

        await ErrosDoBanco.ConferirRecusaAsync(
            () => ExecutarAsync(
                $"UPDATE \"Documento\" SET \"SubstituiDocumentoId\" = '{alheio.Id}' WHERE \"Id\" = '{novo.Id}'"),
            PostgresErrorCodes.ForeignKeyViolation,
            "FK_Documento_Documento_SubstituiDocumentoId_EquipeId");
    }

    [Fact]
    public async Task Apagar_o_documento_leva_junto_as_partes_dele()
    {
        var condicao = await GravarUmDeCadaAsync("Documento");
        var daParte = condicao.Replace("\"Id\"", "\"DocumentoId\"");
        var contar =
            $"""
            SELECT (SELECT count(*) FROM "TrechoDocumento" WHERE {daParte})
                 + (SELECT count(*) FROM "BlocoBusca" WHERE {daParte})
                 + (SELECT count(*) FROM "PerguntaSugerida" WHERE {daParte})
            """;
        Assert.Equal(3L, await ExecutarAsync(contar));

        await ExecutarAsync($"DELETE FROM \"Documento\" WHERE {condicao}");

        Assert.Equal(0L, await ExecutarAsync(contar));
    }

    /// <summary>Devolve a condição que acha, na tabela, a linha gravada aqui.</summary>
    private async Task<string> GravarUmDeCadaAsync(string tabela)
    {
        var empresa = Exemplos.Empresa();
        var (equipe, pessoa) = (Exemplos.Equipe(empresa), Exemplos.Pessoa(empresa));
        var documento = Exemplos.Documento(equipe, pessoa);
        documento.ConcluirIndexacao(1, Exemplos.Agora);
        await banco.GravarAsync(
            empresa, equipe, pessoa,
            new MembroEquipe(equipe.Id, pessoa.Id, PapelEquipe.Diretor, Exemplos.Agora),
            documento,
            new TrechoDocumento(documento, 1, 1, null, "Texto", false, Exemplos.Agora),
            Exemplos.Bloco(documento),
            new PerguntaSugerida(documento, "Pergunta?", Exemplos.Agora));
        var decisao = Exemplos.Decisao(equipe.Id, pessoa.Id);
        var acao = Exemplos.Acao(equipe.Id, pessoa.Id, pessoa.Id);
        var relatorio = Exemplos.Relatorio(equipe.Id, pessoa.Id);
        await banco.GravarComEmpresaAsync(empresa.Id, decisao, acao, relatorio);

        return tabela switch
        {
            "Organizacao" => $"\"Id\" = '{empresa.Id}'",
            "Equipe" => $"\"Id\" = '{equipe.Id}'",
            "Usuario" => $"\"Id\" = '{pessoa.Id}'",
            "MembroEquipe" => $"\"EquipeId\" = '{equipe.Id}'",
            "Documento" => $"\"Id\" = '{documento.Id}'",
            "Decisao" => $"\"Id\" = '{decisao.Id}'",
            "Acao" => $"\"Id\" = '{acao.Id}'",
            "Relatorio" => $"\"Id\" = '{relatorio.Id}'",
            "TrechoDocumento" or "BlocoBusca" or "PerguntaSugerida" =>
                $"\"DocumentoId\" = '{documento.Id}'",
            _ => throw new ArgumentOutOfRangeException(nameof(tabela), tabela, null),
        };
    }

    private async Task<object?> ExecutarAsync(string sql)
    {
        await using var conexao = await banco.ConectarAsync();
        await using var comando = new NpgsqlCommand(sql, conexao);
        return await comando.ExecuteScalarAsync(TestContext.Current.CancellationToken);
    }
}
