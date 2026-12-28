using Plataforma.Application.Comum;

namespace Plataforma.Application.Acesso;

internal static class FalhasDeAcesso
{
    public static readonly Falha SemSessao =
        new(TipoFalha.NaoAutenticado, "Entre de novo para continuar.");

    public static readonly Falha CredenciaisInvalidas = new(
        TipoFalha.NaoAutenticado, "E-mail ou senha incorretos.", "credenciais_invalidas");

    public static readonly Falha EmpresaSuspensa = new(
        TipoFalha.SemPermissao, "O acesso da sua empresa está suspenso.", "empresa_suspensa");

    public static readonly Falha ContaDesativada = new(
        TipoFalha.SemPermissao, "Sua conta está desativada. Fale com o Admin.", "usuario_inativo");

    public static readonly Falha LinkVencido =
        new(TipoFalha.Validacao, "Este link expirou ou já foi usado.");
}
