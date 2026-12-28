using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Plataforma.Domain.Acoes;
using Plataforma.Domain.Auditoria;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Organizacoes;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Banco;

public sealed class AuditoriaTests(BancoDeTeste banco) : IClassFixture<BancoDeTeste>
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cadastro_registra_so_os_campos_liberados()
    {
        var empresa = Exemplos.Empresa("11222333000144");
        var (equipe, pessoa) = (Exemplos.Equipe(empresa), Exemplos.Pessoa(empresa));
        await banco.GravarAsync(
            empresa, equipe, pessoa,
            new MembroEquipe(equipe.Id, pessoa.Id, PapelEquipe.Diretor, Exemplos.Agora));

        var registros = await LerAsync(empresa);

        Assert.Equal(4, registros.Count);
        Assert.All(registros, r =>
        {
            Assert.Equal(AcaoAuditoria.Criou, r.Acao);
            Assert.Null(r.UsuarioId);
        });
        Conferir(
            registros, "Organizacao", empresa.Id,
            """{ "nome": "Empresa", "cnpj": "11222333000144", "status": "Ativa" }""");
        Conferir(
            registros, "Usuario", pessoa.Id, """{ "papelSistema": "Usuario", "ativo": true }""");
        Conferir(registros, "Equipe", equipe.Id, """{ "nome": "Equipe", "ativa": true }""");
        Conferir(
            registros, "MembroEquipe", equipe.Id,
            $$"""
            {
              "usuarioId": "{{pessoa.Id}}",
              "papel": "Diretor",
              "entrouEm": "2026-12-22T12:00:00+00:00",
              "saiuEm": null
            }
            """);
    }

    [Fact]
    public async Task Senha_nova_e_registrada_sem_o_hash_e_com_o_autor()
    {
        var empresa = Exemplos.Empresa();
        var pessoa = Exemplos.Pessoa(empresa);
        await banco.GravarAsync(empresa, pessoa);

        await using (var escopo = banco.Abrir(empresa.Id, usuario: pessoa.Id))
        {
            var lida = await escopo.Banco.Usuarios.SingleAsync(Cancelamento);
            lida.DefinirSenha("outro-hash");
            lida.Desativar();
            await escopo.Banco.SaveChangesAsync(Cancelamento);
        }

        var registro = Assert.Single(
            await LerAsync(empresa), r => r.Acao == AcaoAuditoria.Alterou);
        Assert.Equal(pessoa.Id, registro.UsuarioId);
        ConferirDados(
            """{ "ativo": { "antes": true, "depois": false }, "senhaRedefinida": true }""",
            registro);
    }

    [Fact]
    public async Task Descricao_da_equipe_e_registrada_sem_o_texto()
    {
        var empresa = Exemplos.Empresa();
        var equipe = Exemplos.Equipe(empresa, "Antes");
        await banco.GravarAsync(empresa, equipe);

        await using (var escopo = banco.Abrir(empresa.Id))
        {
            (await escopo.Banco.Equipes.SingleAsync(Cancelamento)).Editar("Depois", "Texto novo");
            await escopo.Banco.SaveChangesAsync(Cancelamento);
        }

        ConferirDados(
            """
            { "nome": { "antes": "Antes", "depois": "Depois" }, "descricaoAlterada": true }
            """,
            Assert.Single(await LerAsync(empresa), r => r.Acao == AcaoAuditoria.Alterou));
    }

    [Fact]
    public async Task Gravacao_que_falha_nao_deixa_registro_nem_o_repete_na_nova_tentativa()
    {
        var empresa = Exemplos.Empresa();
        var ocupado = Exemplos.Equipe(empresa, "Ocupado");
        await banco.GravarAsync(empresa, ocupado);

        await using (var escopo = banco.Abrir(empresa.Id))
        {
            var nova = Exemplos.Equipe(empresa, "ocupado");
            escopo.Banco.Add(nova);
            await Assert.ThrowsAnyAsync<DbUpdateException>(
                () => escopo.Banco.SaveChangesAsync(Cancelamento));
            Assert.DoesNotContain(await LerAsync(empresa), r => r.EntidadeId == nova.Id);

            nova.Editar("Livre", null);
            await escopo.Banco.SaveChangesAsync(Cancelamento);

            Assert.Single(await LerAsync(empresa), r => r.EntidadeId == nova.Id);
        }
    }

    [Fact]
    public async Task Documento_registra_envio_e_vigencia_mas_nao_a_indexacao()
    {
        var empresa = Exemplos.Empresa();
        var (equipe, pessoa) = (Exemplos.Equipe(empresa), Exemplos.Pessoa(empresa));
        var documento = Exemplos.Documento(equipe, pessoa);
        await banco.GravarAsync(empresa, equipe, pessoa, documento);

        await using (var escopo = banco.Abrir(empresa.Id))
        {
            var lido = await escopo.Banco.Documentos.SingleAsync(Cancelamento);
            lido.ConcluirIndexacao(3, Exemplos.Agora);
            await escopo.Banco.SaveChangesAsync(Cancelamento);
            lido.Revogar();
            await escopo.Banco.SaveChangesAsync(Cancelamento);
        }

        var registros = await LerAsync(empresa);
        ConferirDados(
            $$"""
            {
              "equipeId": "{{equipe.Id}}",
              "titulo": "Documento",
              "tipo": "Norma",
              "status": "Vigente",
              "substituiDocumentoId": null
            }
            """,
            Assert.Single(
                registros, r => r.EntidadeId == documento.Id && r.Acao == AcaoAuditoria.Criou));
        ConferirDados(
            """{ "status": { "antes": "Vigente", "depois": "Revogado" } }""",
            Assert.Single(registros, r => r.Acao == AcaoAuditoria.Alterou));
    }

    [Fact]
    public async Task Decisao_e_acao_registram_quem_decidiu_sem_os_textos_longos()
    {
        var empresa = Exemplos.Empresa();
        var (equipe, autor, diretor) =
            (Exemplos.Equipe(empresa), Exemplos.Pessoa(empresa), Exemplos.Pessoa(empresa));
        var decisao = Exemplos.Decisao(equipe.Id, autor.Id);
        var acao = Exemplos.Acao(equipe.Id, autor.Id, diretor.Id);
        await banco.GravarAsync(empresa, equipe, autor, diretor);
        await banco.GravarComEmpresaAsync(empresa.Id, decisao, acao);

        await using (var escopo = banco.Abrir(empresa.Id, usuario: diretor.Id))
        {
            (await escopo.Banco.Decisoes.SingleAsync(Cancelamento))
                .Rejeitar(diretor.Id, "Motivo reservado", Exemplos.Agora);
            (await escopo.Banco.Acoes.SingleAsync(Cancelamento))
                .MudarStatus(StatusAcao.Concluida, Exemplos.Agora);
            await escopo.Banco.SaveChangesAsync(Cancelamento);
        }

        var registros = await LerAsync(empresa);
        ConferirDados(
            $$"""
            {
              "equipeId": "{{equipe.Id}}",
              "titulo": "Decisão",
              "status": "AguardandoAprovacao",
              "propostaPorId": "{{autor.Id}}",
              "avaliadaPorId": null,
              "consultaOrigemId": null
            }
            """,
            Assert.Single(registros, r => r.EntidadeId == decisao.Id && r.Acao == AcaoAuditoria.Criou));
        ConferirDados(
            $$"""
            {
              "status": { "antes": "AguardandoAprovacao", "depois": "Rejeitada" },
              "avaliadaPorId": { "antes": null, "depois": "{{diretor.Id}}" }
            }
            """,
            Assert.Single(registros, r => r.EntidadeId == decisao.Id && r.Acao == AcaoAuditoria.Alterou));
        ConferirDados(
            $$"""
            {
              "equipeId": "{{equipe.Id}}",
              "decisaoId": null,
              "titulo": "Ação",
              "responsavelId": "{{autor.Id}}",
              "prazo": "2099-01-01",
              "status": "Aberta"
            }
            """,
            Assert.Single(registros, r => r.EntidadeId == acao.Id && r.Acao == AcaoAuditoria.Criou));
        ConferirDados(
            """{ "status": { "antes": "Aberta", "depois": "Concluida" } }""",
            Assert.Single(registros, r => r.EntidadeId == acao.Id && r.Acao == AcaoAuditoria.Alterou));
    }

    [Fact]
    public async Task Relatorio_registra_o_periodo_sem_o_texto()
    {
        var empresa = Exemplos.Empresa();
        var (equipe, pessoa) = (Exemplos.Equipe(empresa), Exemplos.Pessoa(empresa));
        var relatorio = Exemplos.Relatorio(equipe.Id, pessoa.Id);
        await banco.GravarAsync(empresa, equipe, pessoa);
        await banco.GravarComEmpresaAsync(empresa.Id, relatorio);

        ConferirDados(
            $$"""
            {
              "equipeId": "{{equipe.Id}}",
              "tipo": "Periodo",
              "periodoInicio": "2026-12-22",
              "periodoFim": "2026-12-22"
            }
            """,
            Assert.Single(await LerAsync(empresa), r => r.EntidadeId == relatorio.Id));
    }

    [Fact]
    public async Task Mudar_um_vinculo_sem_saber_a_empresa_e_erro()
    {
        await using var escopo = banco.Abrir();
        escopo.Banco.Add(new MembroEquipe(
            Guid.NewGuid(), Guid.NewGuid(), PapelEquipe.Diretor, Exemplos.Agora));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => escopo.Banco.SaveChangesAsync(Cancelamento));
    }

    private async Task<List<LogAuditoria>> LerAsync(Organizacao empresa)
    {
        await using var escopo = banco.Abrir(empresa.Id);
        return await escopo.Banco.LogsAuditoria.AsNoTracking().ToListAsync(Cancelamento);
    }

    private static void Conferir(
        List<LogAuditoria> registros, string entidade, Guid id, string dados) =>
        ConferirDados(
            dados, Assert.Single(registros, r => r.Entidade == entidade && r.EntidadeId == id));

    private static void ConferirDados(string esperado, LogAuditoria registro) =>
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(registro.Dados)),
            registro.Dados);
}
