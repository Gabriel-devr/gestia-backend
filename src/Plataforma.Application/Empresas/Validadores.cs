using FluentValidation;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Organizacoes;

namespace Plataforma.Application.Empresas;

internal sealed class ValidadorDeStatusDaEmpresa : AbstractValidator<MudarStatusDaEmpresa>
{
    public ValidadorDeStatusDaEmpresa() =>
        RuleFor(x => x.Status)
            .Must(s => Leitura.Opcao<StatusOrganizacao>(s) is not null)
            .WithMessage("Status inválido.")
            .OverridePropertyName("status");
}
