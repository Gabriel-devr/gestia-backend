namespace Plataforma.Application.Equipes;

// Os campos chegam anuláveis: o que faltar vira a mensagem do campo, e não um erro de leitura.

public sealed record CriarEquipe(
    string? Nome, string? Descricao = null, IReadOnlyList<AdicionarMembro?>? Membros = null);

public sealed record EditarEquipe(string? Nome, string? Descricao = null);

public sealed record AdicionarMembro(string? UsuarioId, string? Papel);
