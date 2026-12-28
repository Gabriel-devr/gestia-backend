using FluentValidation;
using Plataforma.Application.Indexacao;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Consultas;

namespace Plataforma.Application.Assistente;

internal sealed class ValidadorDePergunta : AbstractValidator<Perguntar>
{
    public ValidadorDePergunta() =>
        RuleFor(x => x.Pergunta)
            .Cascade(CascadeMode.Stop)
            // Sem o texto limpo, uma pergunta só de caracteres invisíveis passaria.
            .Must(p => p is not null && TextoLimpo.De(p).Length > 0)
            .WithMessage("Escreva sua pergunta.")
            .NoMaximo(Consulta.TamanhoPergunta)
            .OverridePropertyName("pergunta");
}
