using FluentValidation;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Acoes;

namespace Plataforma.Application.Acoes;

internal sealed class ValidadorDeAcao : AbstractValidator<AcaoConferida>
{
    public ValidadorDeAcao()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x.Dados.Titulo)
            .Obrigatorio("Informe o título.")
            .NoMaximo(Acao.TamanhoTitulo)
            .OverridePropertyName("titulo");
        RuleFor(x => x.Dados.Descricao)
            .NoMaximo(Acao.TamanhoDescricao)
            .OverridePropertyName("descricao");
        RuleFor(x => x.ResponsavelNaEquipe)
            .Equal(true)
            .WithMessage("Escolha alguém da equipe.")
            .OverridePropertyName("responsavelId");
        RuleFor(x => x.Prazo)
            .NotNull()
            .WithMessage("Informe o prazo.")
            .Must((x, prazo) => prazo >= x.Hoje)
            .WithMessage("O prazo não pode estar no passado.")
            .OverridePropertyName("prazo");
        RuleFor(x => x.DecisaoServe)
            .Equal(true)
            .WithMessage("Só uma decisão aprovada desta equipe pode gerar ações.")
            .OverridePropertyName("decisaoId");
    }
}

internal sealed class ValidadorDeStatusDaAcao : AbstractValidator<MudarStatusDaAcao>
{
    public ValidadorDeStatusDaAcao() =>
        RuleFor(x => x.Status)
            .Must(s => Leitura.Opcao<StatusAcao>(s) is not null)
            .WithMessage("Status inválido.")
            .OverridePropertyName("status");
}
