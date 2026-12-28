using FluentValidation;

namespace Plataforma.Application.Relatorios;

/// <summary>Os dias pedidos, já lidos. O que não era um dia está nulo.</summary>
internal sealed record PeriodoPedido(DateOnly? Inicio, DateOnly? Fim, DateOnly Hoje);

internal sealed class ValidadorDePeriodo : AbstractValidator<PeriodoPedido>
{
    public ValidadorDePeriodo()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x.Inicio)
            .NotNull()
            .WithMessage("Informe o início do período.")
            .OverridePropertyName("periodoInicio");
        RuleFor(x => x.Fim)
            .NotNull()
            .WithMessage("Informe o fim do período.")
            .Must((x, fim) => fim <= x.Hoje)
            .WithMessage("O período não pode terminar no futuro.")
            .Must((x, fim) => x.Inicio is null || fim >= x.Inicio)
            .WithMessage("O fim deve ser depois do início.")
            .OverridePropertyName("periodoFim");
    }
}
