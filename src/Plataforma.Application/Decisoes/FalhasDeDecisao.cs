using Plataforma.Application.Comum;

namespace Plataforma.Application.Decisoes;

internal static class FalhasDeDecisao
{
    public static readonly Falha NaoExiste = new(TipoFalha.NaoEncontrado, "Esta decisão não existe.");

    public static readonly Falha ProponenteNaoAvalia = new(
        TipoFalha.SemPermissao, "Quem propôs a decisão não pode avaliá-la.", "proponente_nao_avalia");

    public static readonly Falha JaAvaliada =
        new(TipoFalha.Conflito, "Esta decisão já foi avaliada.");
}
