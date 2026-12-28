using Plataforma.Application.Assistente;

namespace Plataforma.Tests.Unidade.Assistente;

public sealed class MarcasTests
{
    [Theory]
    [InlineData("A regra é esta. [2]", "A regra é esta. [1]", new[] { 2 })]
    [InlineData("Uma. [3] Outra. [1] De novo. [3]", "Uma. [1] Outra. [2] De novo. [1]", new[] { 3, 1 })]
    [InlineData("Uma [2, 4].", "Uma [1] [2].", new[] { 2, 4 })]
    [InlineData("Uma [2][4] e outra[ 4 ; 2 ].", "Uma [1] [2] e outra [2] [1].", new[] { 2, 4 })]
    [InlineData("Uma [2 e 2].", "Uma [1].", new[] { 2 })]
    public void Numera_pela_ordem_em_que_aparecem(string texto, string esperado, int[] paragrafos)
    {
        var (novo, citados) = Marcas.Renumerar(texto, [], enviados: 4);

        Assert.Equal(esperado, novo);
        Assert.Equal(paragrafos, citados);
    }

    [Theory]
    [InlineData("Uma [1-3].", "Uma [1] [2] [3].", new[] { 1, 2, 3 })]
    [InlineData("Uma [2 – 4].", "Uma [1] [2] [3].", new[] { 2, 3, 4 })]
    [InlineData("Uma [3-1].", "Uma [1] [2] [3].", new[] { 1, 2, 3 })]
    [InlineData("Uma [2-2].", "Uma [1].", new[] { 2 })]
    [InlineData("Uma [4, 1-2].", "Uma [1] [2] [3].", new[] { 4, 1, 2 })]
    [InlineData("Uma [0-2].", "Uma [1] [2].", new[] { 1, 2 })]
    [InlineData("Uma [3-999999999].", "Uma [1] [2].", new[] { 3, 4 })]
    [InlineData("Uma [99999999999999-3].", "Uma [1] [2].", new[] { 3, 4 })]
    [InlineData("Uma [5-999999999].", "Uma.", new int[0])]
    public void Intervalo_cita_todos_os_do_meio(string texto, string esperado, int[] paragrafos)
    {
        var (novo, citados) = Marcas.Renumerar(texto, [], enviados: 4);

        Assert.Equal(esperado, novo);
        Assert.Equal(paragrafos, citados);
    }

    [Theory]
    [InlineData("Uma. [1] Inventada. [9]", "Uma. [1] Inventada.", 1)]
    [InlineData("Uma [1, 9].", "Uma [1].", 1)]
    [InlineData("Inventada. [0] [5] [99999999999999]", "Inventada.", 0)]
    [InlineData("No [anexo] da norma.", "No [anexo] da norma.", 0)]
    public void Marca_do_que_nao_foi_enviado_some(string texto, string esperado, int citacoes)
    {
        var (novo, citados) = Marcas.Renumerar(texto, [], enviados: 4);

        Assert.Equal(esperado, novo);
        Assert.Equal(citacoes, citados.Count);
    }

    /// <summary>A lista à parte só vale se o texto não tem marca nenhuma.</summary>
    [Theory]
    [InlineData("Sem marca.", "Sem marca. [1] [2]", 2)]
    [InlineData("Com marca. [9]", "Com marca.", 0)]
    [InlineData("  ", "", 0)]
    public void Marca_esquecida_vai_para_o_fim(string texto, string esperado, int citacoes)
    {
        var (novo, citados) = Marcas.Renumerar(texto, [4, 9, 2, 4], enviados: 4);

        Assert.Equal(esperado, novo);
        Assert.Equal(citacoes, citados.Count);
    }

    [Fact]
    public void Numero_escrito_no_documento_nao_se_passa_por_paragrafo() => Assert.Equal(
        "Ver (3) e (1, 2), no [anexo].", Marcas.Neutralizar("Ver [3] e [1, 2], no [anexo]."));
}
