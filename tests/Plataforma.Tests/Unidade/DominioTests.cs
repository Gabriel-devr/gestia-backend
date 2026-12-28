using Plataforma.Application.Comum;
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
    public void Escopo_nao_troca_de_empresa()
    {
        var (contexto, empresa) = (new ContextoOrganizacao(), Guid.NewGuid());
        contexto.Definir(empresa);
        contexto.Definir(empresa);

        Assert.Throws<InvalidOperationException>(() => contexto.Definir(Guid.NewGuid()));
        Assert.Equal(empresa, contexto.OrganizacaoId);
    }
}
