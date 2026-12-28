using Plataforma.Application.Equipes;
using Plataforma.Application.Fontes;
using Plataforma.Domain.Decisoes;

namespace Plataforma.Application.Decisoes;

/// <param name="Alternativas">Vazio quando não informado, nunca nulo.</param>
/// <param name="ConsultaOrigemId">A pergunta ao assistente que deu origem à proposta, se houver.</param>
/// <param name="Fontes">Na ordem em que foram enviadas.</param>
public sealed record DecisaoDaEquipe(
    Guid Id,
    Guid EquipeId,
    string EquipeNome,
    string Titulo,
    string Contexto,
    string Alternativas,
    string Justificativa,
    StatusDecisao Status,
    Pessoa PropostaPor,
    Pessoa? AvaliadaPor,
    DateTimeOffset? AvaliadaEm,
    string? ComentarioAvaliacao,
    Guid? ConsultaOrigemId,
    IReadOnlyList<TrechoFonte> Fontes,
    DateTimeOffset CriadoEm);
