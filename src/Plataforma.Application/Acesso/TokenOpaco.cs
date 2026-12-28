using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Plataforma.Application.Acesso;

/// <summary>
/// Token aleatório de renovação ou de nova senha. O banco guarda só o resumo: como o valor tem 256
/// bits de acaso, um SHA-256 basta, sem o custo do hash de senha.
/// </summary>
public static class TokenOpaco
{
    public static string Gerar() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public static string Resumir(string? token) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token ?? "")));
}
