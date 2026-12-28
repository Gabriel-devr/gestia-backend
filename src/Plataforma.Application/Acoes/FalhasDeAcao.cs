using Plataforma.Application.Comum;

namespace Plataforma.Application.Acoes;

internal static class FalhasDeAcao
{
    public static readonly Falha NaoExiste = new(TipoFalha.NaoEncontrado, "Esta ação não existe.");

    public static readonly Falha DeOutraPessoa =
        new(TipoFalha.SemPermissao, "Você só atualiza as ações atribuídas a você.");
}
