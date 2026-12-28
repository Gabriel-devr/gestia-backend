using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Plataforma.Api.Seguranca;

public sealed class OpcoesJwt
{
    /// <summary>O HS256 pede uma chave do tamanho do resumo dele.</summary>
    public const int BytesDaChave = 32;

    public string Chave { get; set; } = "";

    public string Emissor { get; set; } = "gestia";

    /// <summary>Curto, porque o site renova o token sozinho. Aceita até 480, para clientes que não renovam.</summary>
    public int ExpiracaoMinutos { get; set; } = 15;

    public SymmetricSecurityKey ChaveDeAssinatura => new(Encoding.UTF8.GetBytes(Chave));
}
