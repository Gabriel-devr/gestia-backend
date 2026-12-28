using FluentValidation;
using Plataforma.Application.Comum;

namespace Plataforma.Application.Validacao;

public static class ValidacaoExtensions
{
    /// <summary>Nulo quando está tudo certo. Senão, todas as falhas, na ordem das regras.</summary>
    public static Falha? Conferir<T>(this IValidator<T> validador, T entrada)
    {
        var resultado = validador.Validate(entrada);
        return resultado.IsValid
            ? null
            : Falha.DeCampos([.. resultado.Errors.Select(e => (e.PropertyName, e.ErrorMessage))]);
    }
}
