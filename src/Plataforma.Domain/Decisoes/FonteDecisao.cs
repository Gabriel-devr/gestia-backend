using Plataforma.Domain.Documentos;

namespace Plataforma.Domain.Decisoes;

/// <summary>Trecho que serve de evidência para a decisão.</summary>
public sealed class FonteDecisao
{
    internal FonteDecisao(Decisao decisao, Evidencia evidencia, int ordem)
    {
        DecisaoId = decisao.Id;
        EquipeId = decisao.EquipeId;
        TrechoId = evidencia.TrechoId;
        DocumentoId = evidencia.DocumentoId;
        Ordem = ordem;
    }

    private FonteDecisao()
    {
    }

    public Guid DecisaoId { get; private set; }

    public Decisao Decisao { get; private set; } = null!;

    public Guid TrechoId { get; private set; }

    public TrechoDocumento Trecho { get; private set; } = null!;

    public Guid DocumentoId { get; private set; }

    /// <summary>Repetida aqui para o banco recusar trecho de outra equipe.</summary>
    public Guid EquipeId { get; private set; }

    /// <summary>A posição em que foi escolhida, a partir de 1.</summary>
    public int Ordem { get; private set; }
}

public readonly record struct Evidencia(Guid TrechoId, Guid DocumentoId);
