using System.Security.Claims;

namespace Plataforma.Api.Seguranca;

/// <summary>
/// O que o token de acesso diz de quem o usa. O papel em cada equipe não entra: ele é lido do banco a
/// cada pedido, para um vínculo encerrado perder o efeito na hora.
/// </summary>
public static class Declaracoes
{
    public const string Usuario = "sub";
    public const string Sessao = "sid";

    /// <summary>Ausente no SuperAdmin.</summary>
    public const string Organizacao = "org";

    public const string Papel = "papel";

    public static Guid? LerId(this ClaimsPrincipal? quem, string declaracao) =>
        Guid.TryParse(quem?.FindFirst(declaracao)?.Value, out var id) ? id : null;
}
