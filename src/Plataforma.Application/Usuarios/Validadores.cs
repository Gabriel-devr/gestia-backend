using FluentValidation;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Usuarios;

internal sealed class ValidadorDeCadastrarMembro : AbstractValidator<CadastrarMembro>
{
    public ValidadorDeCadastrarMembro()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x.Nome)
            .Obrigatorio("Informe o nome.")
            .NoMaximo(Usuario.TamanhoNome)
            .OverridePropertyName("nome");
        RuleFor(x => x.Email)
            .EmailValido()
            .NoMaximo(Usuario.TamanhoEmail)
            .OverridePropertyName("email");
        RuleFor(x => x.EquipeId)
            .Obrigatorio("Escolha a equipe.")
            .OverridePropertyName("equipeId");
        RuleFor(x => x.Papel)
            .Must(p => Leitura.Opcao<PapelEquipe>(p) is not null)
            .WithMessage("Escolha o papel.")
            .OverridePropertyName("papel");
        RuleFor(x => x.Senha).SenhaForte().OverridePropertyName("senha");
    }
}

internal sealed class ValidadorDeTrocarSenha : AbstractValidator<TrocarSenha>
{
    public ValidadorDeTrocarSenha() =>
        RuleFor(x => x.NovaSenha).SenhaForte().OverridePropertyName("novaSenha");
}

internal sealed class ValidadorDeMudarSituacao : AbstractValidator<MudarSituacao>
{
    public ValidadorDeMudarSituacao() =>
        RuleFor(x => x.Ativo)
            .NotNull()
            .WithMessage("Informe se a pessoa fica ativa.")
            .OverridePropertyName("ativo");
}
