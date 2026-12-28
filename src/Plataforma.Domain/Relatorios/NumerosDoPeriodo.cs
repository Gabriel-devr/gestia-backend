namespace Plataforma.Domain.Relatorios;

/// <summary>O que foi criado no período, pela situação que tinha quando o relatório foi gerado.</summary>
/// <param name="AcoesAtrasadas">Abertas ou em andamento, com o prazo vencido.</param>
public sealed record NumerosDoPeriodo(
    int DecisoesPropostas,
    int DecisoesAprovadas,
    int DecisoesAguardando,
    int Acoes,
    int AcoesConcluidas,
    int AcoesAtrasadas,
    int DocumentosEnviados);
