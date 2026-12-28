using Plataforma.Application.Equipes;
using Plataforma.Domain.Acoes;

namespace Plataforma.Application.Acoes;

/// <param name="Descricao">Vazio quando não informado, nunca nulo.</param>
/// <param name="Decisao">Nula nas ações avulsas.</param>
public sealed record AcaoDaEquipe(
    Guid Id,
    Guid EquipeId,
    string EquipeNome,
    string Titulo,
    string Descricao,
    DecisaoDeOrigem? Decisao,
    Pessoa Responsavel,
    Pessoa CriadaPor,
    DateOnly Prazo,
    StatusAcao Status,
    DateTimeOffset? ConcluidaEm,
    DateTimeOffset CriadoEm);

public sealed record DecisaoDeOrigem(Guid Id, string Titulo);
