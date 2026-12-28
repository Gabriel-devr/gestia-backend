using Plataforma.Application.Equipes;
using Plataforma.Application.Fontes;
using Plataforma.Domain.Relatorios;

namespace Plataforma.Application.Relatorios;

/// <param name="PeriodoFim">O último dia, que faz parte do período.</param>
public record ResumoDeRelatorio(
    Guid Id,
    Guid EquipeId,
    string EquipeNome,
    TipoRelatorio Tipo,
    DateOnly PeriodoInicio,
    DateOnly PeriodoFim,
    Pessoa GeradoPor,
    DateTimeOffset CriadoEm);

public sealed record RelatorioDaEquipe : ResumoDeRelatorio
{
    public RelatorioDaEquipe(
        ResumoDeRelatorio resumo,
        NumerosDoRelatorio numeros,
        string conteudoMarkdown,
        IReadOnlyList<TrechoFonte> fontes)
        : base(resumo) =>
        (Numeros, ConteudoMarkdown, Fontes) = (numeros, conteudoMarkdown, fontes);

    public NumerosDoRelatorio Numeros { get; }

    /// <summary>Títulos, parágrafos, listas, negrito e marcas [1], [2].</summary>
    public string ConteudoMarkdown { get; }

    /// <summary>A posição na lista é o número citado no texto.</summary>
    public IReadOnlyList<TrechoFonte> Fontes { get; }
}

/// <summary>Contados no banco quando o relatório foi gerado, e não pelo modelo que escreve o texto.</summary>
public sealed record NumerosDoRelatorio(
    int DecisoesPropostas,
    int DecisoesAprovadas,
    int DecisoesAguardando,
    int Acoes,
    int AcoesConcluidas,
    int AcoesAtrasadas,
    int DocumentosEnviados);
