using Plataforma.Application.Comum;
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
    public void Escopo_nao_troca_de_empresa()
    {
        var (contexto, empresa) = (new ContextoOrganizacao(), Guid.NewGuid());
        contexto.Definir(empresa);
        contexto.Definir(empresa);

        Assert.Throws<InvalidOperationException>(() => contexto.Definir(Guid.NewGuid()));
        Assert.Equal(empresa, contexto.OrganizacaoId);
    }
}
