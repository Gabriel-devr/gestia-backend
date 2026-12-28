using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Plataforma.Api.Seguranca;

public sealed class OpcoesJwt
{
    /// <summary>O HS256 pede uma chave do tamanho do resumo dele.</summary>
    public const int BytesDaChave = 32;

    public string Chave { get; set; } = "";

    public string Emissor { get; set; } = "gestia";

    /// <summary>Até 8 horas: enquanto o site não renova a sessão, a pessoa entra de novo ao fim dela.</summary>
    public int ExpiracaoMinutos { get; set; } = 480;

    public SymmetricSecurityKey ChaveDeAssinatura => new(Encoding.UTF8.GetBytes(Chave));
}
