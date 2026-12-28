namespace Plataforma.Application.Decisoes;

public sealed record ProporDecisao(
    string? Titulo,
    string? Contexto,
    string? Justificativa,
    string? Alternativas = null,
    IReadOnlyList<string?>? TrechoIds = null,
    string? ConsultaOrigemId = null);

public sealed record AprovarDecisao(string? Comentario = null);

public sealed record RejeitarDecisao(string? Comentario);
