using FluentValidation;
using Plataforma.Application.Validacao;

namespace Plataforma.Tests.Unidade;

public sealed class RegrasTests
{
    [Theory]
    [InlineData("segredo123", true)]
    [InlineData("ÁÉÍÓÚãõ1", true)]
    [InlineData("com espaço 1", true)]
    [InlineData("curta12", false)]
    [InlineData("sem numero", false)]
    [InlineData("1234567890", false)]
    // Dígitos de outros alfabetos não contam, como na tela.
    [InlineData("segredo\u0661\u0662", false)]
    // Cada emoji ocupa duas posições no .NET, mas é um caractere só.
    [InlineData("a1\U0001F600\U0001F600\U0001F600", false)]
    [InlineData("segredo\n123", false)]
    [InlineData(null, false)]
    public void Senha_segue_a_regra_da_tela(string? senha, bool valida) =>
        Assert.Equal(valida, Passa(r => r.SenhaForte(), senha));

    [Theory]
    [InlineData("ana@nova.example", true)]
    [InlineData("  ana@nova.example  ", true)]
    [InlineData("ana@nova", false)]
    [InlineData("ana@@nova.example", false)]
    [InlineData("ana maria@nova.example", false)]
    [InlineData("@nova.example", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Email_segue_a_regra_da_tela(string? email, bool valido) =>
        Assert.Equal(valido, Passa(r => r.EmailValido(), email));

    [Theory]
    [InlineData("  12345  ", true)]
    [InlineData("123456", false)]
    [InlineData(null, true)]
    public void Tamanho_ignora_os_espacos_das_pontas(string? texto, bool cabe) =>
        Assert.Equal(cabe, Passa(r => r.NoMaximo(5), texto));

    private static bool Passa(Action<IRuleBuilder<Campo, string?>> regra, string? valor)
    {
        var validador = new InlineValidator<Campo>();
        regra(validador.RuleFor(x => x.Valor));
        return validador.Validate(new Campo(valor)).IsValid;
    }

    private sealed record Campo(string? Valor);
}
