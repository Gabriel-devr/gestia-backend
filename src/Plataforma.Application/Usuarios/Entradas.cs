namespace Plataforma.Application.Usuarios;

// Os campos chegam anuláveis: o que faltar vira a mensagem do campo, e não um erro de leitura.

public sealed record CadastrarMembro(
    string? Nome, string? Email, string? EquipeId, string? Papel, string? Senha);

public sealed record TrocarSenha(string? NovaSenha);

public sealed record MudarSituacao(bool? Ativo);
