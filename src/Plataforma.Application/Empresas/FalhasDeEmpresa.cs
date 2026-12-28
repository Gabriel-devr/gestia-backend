using Plataforma.Application.Comum;

namespace Plataforma.Application.Empresas;

internal static class FalhasDeEmpresa
{
    public static readonly Falha NaoExiste =
        new(TipoFalha.NaoEncontrado, "Esta empresa não existe.");
}
