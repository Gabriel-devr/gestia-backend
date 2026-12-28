using FluentValidation;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Equipes;

namespace Plataforma.Application.Equipes;

internal sealed class ValidadorDeCriarEquipe : AbstractValidator<CriarEquipe>
{
    public ValidadorDeCriarEquipe()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x.Nome).NomeDeEquipe();
        RuleFor(x => x.Descricao).DescricaoDeEquipe();
    }
}

internal sealed class ValidadorDeEditarEquipe : AbstractValidator<EditarEquipe>
{
    public ValidadorDeEditarEquipe()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x.Nome).NomeDeEquipe();
        RuleFor(x => x.Descricao).DescricaoDeEquipe();
    }
}

internal static class RegrasDeEquipe
{
    public static void NomeDeEquipe<T>(this IRuleBuilderInitial<T, string?> regra) => regra
        .Obrigatorio("Informe o nome da equipe.")
        .NoMaximo(Equipe.TamanhoNome)
        .OverridePropertyName("nome");

    public static void DescricaoDeEquipe<T>(this IRuleBuilderInitial<T, string?> regra) => regra
        .NoMaximo(Equipe.TamanhoDescricao)
        .OverridePropertyName("descricao");
}
