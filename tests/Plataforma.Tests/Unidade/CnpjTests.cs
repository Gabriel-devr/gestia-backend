using Plataforma.Domain.Organizacoes;

namespace Plataforma.Tests.Unidade;

public sealed class CnpjTests
{
    [Theory]
    [InlineData("12.345.678/0001-90", "12345678000190", true)]
    [InlineData(" 12.abc.345/01de-35 ", "12ABC34501DE35", true)]
    [InlineData("12.345.678/0001-9A", "1234567800019A", false)]
    [InlineData("12.345.678/0001", "123456780001", false)]
    [InlineData("12_345_678_0001_90", "12_345_678_0001_90", false)]
    [InlineData(null, "", false)]
    public void Normaliza_e_valida(string? digitado, string normalizado, bool valido)
    {
        Assert.Equal(normalizado, Cnpj.Normalizar(digitado));
        Assert.Equal(valido, Cnpj.Valido(normalizado));
    }

    [Fact]
    public void Volta_a_pontuacao_ao_exibir() =>
        Assert.Equal("12.ABC.345/01DE-35", Cnpj.Formatar("12ABC34501DE35"));
}
