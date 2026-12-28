using Plataforma.Application.Comum;

namespace Plataforma.Application.Relatorios;

internal static class FalhasDeRelatorio
{
    public static readonly Falha NaoExiste =
        new(TipoFalha.NaoEncontrado, "Este relatório não existe.");
}
