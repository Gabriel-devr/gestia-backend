using Plataforma.Domain.Acoes;
using Plataforma.Domain.Decisoes;
using Plataforma.Domain.Documentos;

namespace Plataforma.Application.Relatorios;

/// <summary>O que a equipe fez no período, como estava no instante da leitura.</summary>
/// <param name="Decisoes">As mais recentes. Podem ser menos que o total, como as outras listas.</param>
/// <param name="Trechos">Os que sustentam as decisões da lista, sem repetir.</param>
public sealed record DadosDoPeriodo(
    DateOnly Inicio,
    DateOnly Fim,
    TotaisDoPeriodo Totais,
    IReadOnlyList<DecisaoDoPeriodo> Decisoes,
    IReadOnlyList<TrechoDoPeriodo> Trechos,
    IReadOnlyList<AcaoDoPeriodo> Acoes,
    IReadOnlyList<DocumentoDoPeriodo> Documentos);

/// <summary>Contados no banco. O texto só pode usar estes.</summary>
public sealed record TotaisDoPeriodo(
    int DecisoesPropostas,
    int DecisoesAprovadas,
    int DecisoesAguardando,
    int DecisoesRejeitadas,
    int Acoes,
    int AcoesConcluidas,
    int AcoesEmAndamento,
    int AcoesCanceladas,
    int AcoesAtrasadas,
    int DocumentosEnviados,
    int DocumentosComErro)
{
    public bool SemNada => DecisoesPropostas + Acoes + DocumentosEnviados == 0;
}

public sealed record DecisaoDoPeriodo(
    string Titulo,
    string Contexto,
    string Justificativa,
    StatusDecisao Status,
    string? Comentario,
    IReadOnlyList<Guid> TrechoIds);

public sealed record TrechoDoPeriodo(
    Guid Id, string DocumentoTitulo, StatusDocumento Vigencia, string? Secao, string Texto);

public sealed record AcaoDoPeriodo(
    string Titulo, string Descricao, StatusAcao Status, DateOnly Prazo, bool Atrasada);

public sealed record DocumentoDoPeriodo(
    string Titulo, TipoDocumento Tipo, StatusDocumento Status, string? Erro);
