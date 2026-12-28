using System.Text;
using System.Text.RegularExpressions;
using FluentValidation;

namespace Plataforma.Application.Validacao;

/// <summary>Regras de campo com as mesmas exigências das telas.</summary>
public static partial class Regras
{
    /// <summary>Texto só com espaços conta como vazio.</summary>
    public static IRuleBuilderOptions<T, string?> Obrigatorio<T>(
        this IRuleBuilder<T, string?> regra, string mensagem) =>
        regra.Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage(mensagem);

    /// <summary>Conta o texto sem os espaços das pontas, que não são gravados.</summary>
    public static IRuleBuilderOptions<T, string?> NoMaximo<T>(
        this IRuleBuilder<T, string?> regra, int tamanho) =>
        regra.Must(v => (v?.Trim().Length ?? 0) <= tamanho)
            .WithMessage($"Use no máximo {tamanho} caracteres.");

    public static IRuleBuilderOptions<T, string?> EmailValido<T>(
        this IRuleBuilder<T, string?> regra) =>
        regra.Must(v => v is not null && Email().IsMatch(v.Trim()))
            .WithMessage("Informe um e-mail válido.");

    public static IRuleBuilderOptions<T, string?> SenhaForte<T>(
        this IRuleBuilder<T, string?> regra) =>
        regra.Must(v => v is not null && Forte(v))
            .WithMessage("Use pelo menos 8 caracteres, com letras e números.");

    private static bool Forte(string senha)
    {
        var caracteres = senha.EnumerateRunes().ToList();
        return caracteres.Count >= 8
            && caracteres.Exists(Rune.IsLetter)
            && senha.Any(char.IsAsciiDigit)
            // A tela não aceita quebra de linha: aceitar aqui criaria uma senha impossível de digitar.
            && senha.IndexOfAny(['\n', '\r', '\u2028', '\u2029']) < 0;
    }

    [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]+\z")]
    private static partial Regex Email();
}
