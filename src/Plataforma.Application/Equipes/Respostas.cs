using Plataforma.Domain.Equipes;

namespace Plataforma.Application.Equipes;

public sealed record Pessoa(Guid Id, string Nome);

/// <param name="Diretores">Inclui quem está com a conta desativada, como o total.</param>
public sealed record EquipeResumo(
    Guid Id,
    string Nome,
    string Descricao,
    bool Ativa,
    IReadOnlyList<Pessoa> Diretores,
    int TotalMembros);

public sealed record EquipeDetalhe(
    Guid Id,
    string Nome,
    string Descricao,
    bool Ativa,
    IReadOnlyList<Pessoa> Diretores,
    int TotalMembros,
    IReadOnlyList<Membro> Membros);

/// <param name="PodeRedefinirSenha">Se quem pede pode trocar a senha desta pessoa.</param>
public sealed record Membro(
    Guid UsuarioId,
    string Nome,
    string Email,
    PapelEquipe Papel,
    bool Ativo,
    DateTimeOffset EntrouEm,
    bool PodeRedefinirSenha);

/// <summary>Vínculo visto a partir da pessoa.</summary>
public sealed record EquipeDoUsuario(Guid EquipeId, string Nome, PapelEquipe Papel);
