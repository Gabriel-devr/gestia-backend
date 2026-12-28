using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Domain.Relatorios;

/// <summary>O resumo de um período da equipe. Não muda depois de gravado, nem os números.</summary>
public sealed class Relatorio
{
    private readonly List<RelatorioFonte> _fontes = [];

    /// <param name="periodoFim">O último dia, que faz parte do período.</param>
    /// <param name="trechoIds">Os citados, na ordem dos números do texto.</param>
    public Relatorio(
        Guid equipeId,
        Guid geradoPorId,
        DateOnly periodoInicio,
        DateOnly periodoFim,
        NumerosDoPeriodo numeros,
        string conteudoMarkdown,
        IEnumerable<Guid> trechoIds,
        DateTimeOffset criadoEm,
        Guid? id = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(periodoFim, periodoInicio);
        Id = id ?? Guid.CreateVersion7();
        EquipeId = equipeId;
        GeradoPorId = geradoPorId;
        Tipo = TipoRelatorio.Periodo;
        PeriodoInicio = periodoInicio;
        PeriodoFim = periodoFim;
        Numeros = numeros;
        ConteudoMarkdown = conteudoMarkdown;
        CriadoEm = criadoEm;
        _fontes.AddRange(trechoIds.Select((t, i) => new RelatorioFonte(this, t, i + 1)));
    }

    private Relatorio()
    {
    }

    public Guid Id { get; private set; }

    public Guid EquipeId { get; private set; }

    public Equipe Equipe { get; private set; } = null!;

    public Guid GeradoPorId { get; private set; }

    public Usuario GeradoPor { get; private set; } = null!;

    public TipoRelatorio Tipo { get; private set; }

    public DateOnly PeriodoInicio { get; private set; }

    public DateOnly PeriodoFim { get; private set; }

    public NumerosDoPeriodo Numeros { get; private set; } = null!;

    /// <summary>Com as marcas <c>[1]</c>, <c>[2]</c> depois do que cada fonte sustenta.</summary>
    public string ConteudoMarkdown { get; private set; } = "";

    public IReadOnlyList<RelatorioFonte> Fontes => _fontes;

    public DateTimeOffset CriadoEm { get; private set; }
}
