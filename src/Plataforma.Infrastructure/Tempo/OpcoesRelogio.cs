namespace Plataforma.Infrastructure.Tempo;

public sealed class OpcoesRelogio
{
    private const string Padrao = "America/Sao_Paulo";

    /// <summary>Fuso que define o dia. Vazio vale como o padrão.</summary>
    public string? Fuso { get; set; }

    public string FusoEmUso => string.IsNullOrWhiteSpace(Fuso) ? Padrao : Fuso;
}
