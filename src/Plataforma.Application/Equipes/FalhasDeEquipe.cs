using Plataforma.Application.Comum;

namespace Plataforma.Application.Equipes;

public static class FalhasDeEquipe
{
    /// <summary>Vale também para a equipe de outra empresa, que não pode nem revelar que existe.</summary>
    public static readonly Falha NaoExiste =
        new(TipoFalha.NaoEncontrado, "Esta equipe não existe.");

    internal static readonly Falha VinculoNaoExiste =
        new(TipoFalha.NaoEncontrado, "Este vínculo não existe.");

    internal static readonly Falha SemDiretor = new(
        TipoFalha.Conflito,
        "A equipe não pode ficar sem diretor. Adicione outro antes de encerrar este vínculo.");
}
