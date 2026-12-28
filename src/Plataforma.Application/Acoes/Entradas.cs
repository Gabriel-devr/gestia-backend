namespace Plataforma.Application.Acoes;

public sealed record CriarAcao(
    string? Titulo,
    string? ResponsavelId,
    string? Prazo,
    string? Descricao = null,
    string? DecisaoId = null);

public sealed record MudarStatusDaAcao(string? Status);
