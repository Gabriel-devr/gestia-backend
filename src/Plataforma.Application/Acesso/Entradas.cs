namespace Plataforma.Application.Acesso;

// Os campos chegam anuláveis: o que faltar vira a mensagem do campo, e não um erro de leitura.

public sealed record Credenciais(string? Email, string? Senha);

public sealed record CadastrarEmpresa(NovaEmpresa? Empresa, NovoAdmin? Admin);

public sealed record NovaEmpresa(string? Nome, string? Cnpj);

public sealed record NovoAdmin(string? Nome, string? Email, string? Senha);

public sealed record EsqueciSenha(string? Email);

public sealed record RedefinirSenhaComToken(string? Token, string? NovaSenha);
