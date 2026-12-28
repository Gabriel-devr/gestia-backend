using Plataforma.Domain.Documentos;

namespace Plataforma.Domain.Relatorios;

/// <summary>Trecho que sustenta uma parte do relatório.</summary>
public sealed class RelatorioFonte
{
    internal RelatorioFonte(Relatorio relatorio, Guid trechoId, int ordem)
    {
        RelatorioId = relatorio.Id;
        EquipeId = relatorio.EquipeId;
        TrechoId = trechoId;
        Ordem = ordem;
    }

    private RelatorioFonte()
    {
    }

    public Guid RelatorioId { get; private set; }

    public Relatorio Relatorio { get; private set; } = null!;

    public Guid TrechoId { get; private set; }

    public TrechoDocumento Trecho { get; private set; } = null!;

    /// <summary>Repetida aqui para o banco recusar trecho de outra equipe.</summary>
    public Guid EquipeId { get; private set; }

    /// <summary>O número da marca no texto, a partir de 1.</summary>
    public int Ordem { get; private set; }
}
