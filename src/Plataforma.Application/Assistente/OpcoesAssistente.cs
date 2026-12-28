namespace Plataforma.Application.Assistente;

public sealed class OpcoesAssistente
{
    /// <summary>
    /// Distância de cosseno, de 0 a 2, a partir da qual um bloco não tem a ver com a pergunta. Depende do
    /// modelo de embedding.
    /// </summary>
    public double LimiteDeDistancia { get; set; } = 0.5;

    /// <summary>De quanto uma pergunta dispõe, somando todos os pedidos que ela faz.</summary>
    public TimeSpan Prazo { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Igual a <see cref="Prazo"/>, para um relatório, que é mais longo.</summary>
    public TimeSpan PrazoDoRelatorio { get; set; } = TimeSpan.FromSeconds(90);

    /// <summary>Falso para toda pergunta ir ao modelo, o que serve para comparar modelos.</summary>
    public bool ReaproveitarRespostas { get; set; } = true;

    public bool Validas =>
        LimiteDeDistancia is > 0 and <= 2 && Serve(Prazo) && Serve(PrazoDoRelatorio);

    private static bool Serve(TimeSpan prazo) => prazo > TimeSpan.Zero && prazo <= TimeSpan.FromMinutes(5);
}
