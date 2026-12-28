using Plataforma.Application.Comum;
using Plataforma.Domain.Acoes;
using Plataforma.Domain.Decisoes;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Unidade;

public sealed class DominioTests
{
    [Theory]
    [InlineData(PapelSistema.SuperAdmin, true)]
    [InlineData(PapelSistema.Admin, false)]
    [InlineData(PapelSistema.Usuario, false)]
    public void So_o_SuperAdmin_fica_sem_empresa(PapelSistema papel, bool comEmpresa)
    {
        Guid? empresa = comEmpresa ? Guid.NewGuid() : null;

        Assert.Throws<ArgumentException>(
            () => new Usuario(empresa, "Pessoa", "pessoa@exemplo.com", papel, Exemplos.Agora));
    }

    [Fact]
    public void Vinculo_so_encerra_aberto_e_so_reabre_encerrado()
    {
        var vinculo = new MembroEquipe(
            Guid.NewGuid(), Guid.NewGuid(), PapelEquipe.Colaborador, Exemplos.Agora);

        Assert.Throws<InvalidOperationException>(
            () => vinculo.Reabrir(PapelEquipe.Diretor, Exemplos.Agora));
        vinculo.Encerrar(Exemplos.Agora);
        Assert.Throws<InvalidOperationException>(() => vinculo.Encerrar(Exemplos.Agora));
    }

    [Fact]
    public void So_documento_vigente_da_mesma_equipe_e_substituido()
    {
        var empresa = Exemplos.Empresa();
        var pessoa = Exemplos.Pessoa(empresa);
        var (equipe, outra) = (Exemplos.Equipe(empresa), Exemplos.Equipe(empresa));
        var (anterior, novo) =
            (Exemplos.Documento(equipe, pessoa), Exemplos.Documento(equipe, pessoa));

        Assert.Throws<InvalidOperationException>(
            () => Exemplos.Documento(outra, pessoa).Substituir(anterior));
        novo.Substituir(anterior);

        Assert.Equal(anterior.Id, novo.SubstituiDocumentoId);
        Assert.Equal(StatusDocumento.Substituido, anterior.Status);
        Assert.Throws<InvalidOperationException>(
            () => Exemplos.Documento(equipe, pessoa).Substituir(anterior));
        Assert.Throws<InvalidOperationException>(anterior.Revogar);
        Assert.Throws<InvalidOperationException>(() => anterior.Reativar(Exemplos.Agora));
    }

    [Fact]
    public void Reativar_conta_como_indexado_de_novo_so_se_estava_revogado_e_indexado()
    {
        var empresa = Exemplos.Empresa();
        var (equipe, pessoa) = (Exemplos.Equipe(empresa), Exemplos.Pessoa(empresa));
        var (indexado, naFila) =
            (Exemplos.Documento(equipe, pessoa), Exemplos.Documento(equipe, pessoa));
        var depois = Exemplos.Agora.AddDays(1);
        indexado.ConcluirIndexacao(1, Exemplos.Agora);

        indexado.Reativar(depois);
        Assert.Equal(Exemplos.Agora, indexado.IndexadoEm);
        indexado.Revogar();
        indexado.Reativar(depois);
        naFila.Revogar();
        naFila.Reativar(depois);

        Assert.Equal((StatusDocumento.Vigente, depois), (indexado.Status, indexado.IndexadoEm));
        Assert.Equal((StatusDocumento.Vigente, null), (naFila.Status, naFila.IndexadoEm));
    }

    [Fact]
    public void Decisao_e_avaliada_uma_vez_e_nunca_por_quem_propos()
    {
        var (autor, diretor) = (Guid.NewGuid(), Guid.NewGuid());
        var decisao = Exemplos.Decisao(Guid.NewGuid(), autor);

        Assert.Throws<InvalidOperationException>(() => decisao.Aprovar(autor, null, Exemplos.Agora));
        Assert.Throws<ArgumentException>(() => decisao.Rejeitar(diretor, " ", Exemplos.Agora));
        Assert.Equal(StatusDecisao.AguardandoAprovacao, decisao.Status);
        decisao.Aprovar(diretor, "  ", Exemplos.Agora);

        Assert.Equal((StatusDecisao.Aprovada, null), (decisao.Status, decisao.ComentarioAvaliacao));
        Assert.Throws<InvalidOperationException>(
            () => decisao.Rejeitar(diretor, "Motivo", Exemplos.Agora));
    }

    [Fact]
    public void Repetir_o_status_da_acao_nao_muda_a_data_de_conclusao()
    {
        var acao = Exemplos.Acao(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        acao.MudarStatus(StatusAcao.Concluida, Exemplos.Agora);
        acao.MudarStatus(StatusAcao.Concluida, Exemplos.Agora.AddDays(1));
        Assert.Equal(Exemplos.Agora, acao.ConcluidaEm);
        acao.MudarStatus(StatusAcao.Aberta, Exemplos.Agora.AddDays(2));

        Assert.Null(acao.ConcluidaEm);
    }

    [Fact]
    public void Escopo_nao_troca_de_empresa()
    {
        var (contexto, empresa) = (new ContextoOrganizacao(), Guid.NewGuid());
        contexto.Definir(empresa);
        contexto.Definir(empresa);

        Assert.Throws<InvalidOperationException>(() => contexto.Definir(Guid.NewGuid()));
        Assert.Equal(empresa, contexto.OrganizacaoId);
    }
}
