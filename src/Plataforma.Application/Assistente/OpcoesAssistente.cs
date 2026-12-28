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

    /// <summary>Falso para toda pergunta ir ao modelo, o que serve para comparar modelos.</summary>
    public bool ReaproveitarRespostas { get; set; } = true;

    public bool Validas =>
        LimiteDeDistancia is > 0 and <= 2 && Prazo > TimeSpan.Zero && Prazo <= TimeSpan.FromMinutes(5);
}
