using FluentValidation;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Acesso;

// A chave de cada campo é a que a tela procura em "errors". Só a primeira falha do campo aparece.

internal sealed class ValidadorDeCredenciais : AbstractValidator<Credenciais>
{
    public ValidadorDeCredenciais()
    {
        RuleFor(x => x.Email).Obrigatorio("Informe seu e-mail.").OverridePropertyName("email");
        RuleFor(x => x.Senha).Obrigatorio("Informe sua senha.").OverridePropertyName("senha");
    }
}

internal sealed class ValidadorDeCadastro : AbstractValidator<CadastrarEmpresa>
{
    public ValidadorDeCadastro()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x.Empresa == null ? null : x.Empresa.Nome)
            .Obrigatorio("Informe o nome da empresa.")
            .NoMaximo(Organizacao.TamanhoNome)
            .OverridePropertyName("empresa.nome");
        RuleFor(x => x.Empresa == null ? null : x.Empresa.Cnpj)
            .Must(cnpj => Cnpj.Valido(Cnpj.Normalizar(cnpj)))
            .WithMessage("Informe um CNPJ válido.")
            .OverridePropertyName("empresa.cnpj");
        RuleFor(x => x.Admin == null ? null : x.Admin.Nome)
            .Obrigatorio("Informe seu nome.")
            .NoMaximo(Usuario.TamanhoNome)
            .OverridePropertyName("admin.nome");
        RuleFor(x => x.Admin == null ? null : x.Admin.Email)
            .EmailValido()
            .NoMaximo(Usuario.TamanhoEmail)
            .OverridePropertyName("admin.email");
        RuleFor(x => x.Admin == null ? null : x.Admin.Senha)
            .SenhaForte()
            .OverridePropertyName("admin.senha");
    }
}

internal sealed class ValidadorDeEsqueciSenha : AbstractValidator<EsqueciSenha>
{
    public ValidadorDeEsqueciSenha() =>
        RuleFor(x => x.Email).EmailValido().OverridePropertyName("email");
}

internal sealed class ValidadorDeRedefinirSenha : AbstractValidator<RedefinirSenhaComToken>
{
    public ValidadorDeRedefinirSenha() =>
        RuleFor(x => x.NovaSenha).SenhaForte().OverridePropertyName("novaSenha");
}
