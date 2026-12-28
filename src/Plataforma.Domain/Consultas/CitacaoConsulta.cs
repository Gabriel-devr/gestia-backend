using Plataforma.Domain.Documentos;

namespace Plataforma.Domain.Consultas;

/// <summary>Trecho que sustenta uma parte da resposta.</summary>
public sealed class CitacaoConsulta
{
    internal CitacaoConsulta(Consulta consulta, Guid trechoId, int ordem)
    {
        ConsultaId = consulta.Id;
        EquipeId = consulta.EquipeId;
        TrechoId = trechoId;
        Ordem = ordem;
    }

    private CitacaoConsulta()
    {
    }

    public Guid ConsultaId { get; private set; }

    public Consulta Consulta { get; private set; } = null!;

    public Guid TrechoId { get; private set; }

    public TrechoDocumento Trecho { get; private set; } = null!;

    /// <summary>Repetida aqui para o banco recusar trecho de outra equipe.</summary>
    public Guid EquipeId { get; private set; }

    /// <summary>O número da marca na resposta, a partir de 1.</summary>
    public int Ordem { get; private set; }
}
