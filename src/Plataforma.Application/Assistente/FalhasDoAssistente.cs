using Plataforma.Application.Comum;

namespace Plataforma.Application.Assistente;

internal static class FalhasDoAssistente
{
    public static readonly Falha NaoExiste = new(TipoFalha.NaoEncontrado, "Esta consulta não existe.");

    public static readonly Falha Indisponivel = new(
        TipoFalha.AssistenteIndisponivel,
        "O assistente está sobrecarregado. Tente de novo em instantes.");

    public static readonly Falha Demorou = new(
        TipoFalha.TempoEsgotado,
        "O assistente demorou demais para responder. Tente de novo em instantes.");
}
