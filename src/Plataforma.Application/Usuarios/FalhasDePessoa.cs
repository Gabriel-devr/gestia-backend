using Plataforma.Application.Comum;

namespace Plataforma.Application.Usuarios;

internal static class FalhasDePessoa
{
    public static readonly Falha NaoExiste =
        new(TipoFalha.NaoEncontrado, "Esta pessoa não existe.");

    public static readonly Falha EquipeQueNaoDirige = new(
        TipoFalha.SemPermissao, "Você só cadastra pessoas nas equipes que dirige.");

    public static readonly Falha PropriaSenha = new(
        TipoFalha.Conflito,
        "Você não pode redefinir a própria senha por aqui. Use \"Esqueci a senha\".");

    public static readonly Falha SenhaForaDoAlcance = new(
        TipoFalha.SemPermissao,
        "Você só redefine a senha de colaboradores das suas equipes que não dirigem nenhuma. "
            + "Nos outros casos, fale com o Admin.");

    public static readonly Falha PropriaConta =
        new(TipoFalha.Conflito, "Você não pode desativar a própria conta.");
}
