using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Plataforma.Api.Configuracao;

namespace Plataforma.Api.Pipeline;

/// <summary>
/// Põe em <c>RemoteIpAddress</c> o IP de quem fez o pedido, atrás dos proxies de produção.
/// </summary>
/// <remarks>
/// O <c>UseForwardedHeaders</c> não serve aqui: ele confia por endereço de proxy ou número de
/// saltos, e a hospedagem não garante nenhum dos dois.
/// </remarks>
public sealed class IpDoCliente(RequestDelegate proximo, IOptions<OpcoesProxy> opcoes)
{
    public const string CabecalhoDoSegredo = "X-Gestia-Origem";
    public const string CabecalhoDoSite = "x-vercel-forwarded-for";
    public const string CabecalhoDaBorda = "X-Real-IP";

    private readonly byte[] _segredo = Resumo(opcoes.Value.Segredo);

    public Task InvokeAsync(HttpContext contexto)
    {
        // Quem chama a API direto pode inventar o cabeçalho do site. Só o segredo prova a origem.
        var cabecalho = VeioDoSite(contexto.Request) ? CabecalhoDoSite : CabecalhoDaBorda;
        var ip = IPAddress.TryParse(contexto.Request.Headers[cabecalho], out var informado)
            ? informado
            : contexto.Connection.RemoteIpAddress;

        contexto.Connection.RemoteIpAddress = ip is null ? null : Agrupar(ip);
        return proximo(contexto);
    }

    /// <summary>
    /// Reduz o IPv6 ao bloco <c>/64</c>: uma pessoa só costuma receber o bloco inteiro e teria
    /// endereços à vontade para fugir do limite de pedidos.
    /// </summary>
    private static IPAddress Agrupar(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6)
        {
            return ip.MapToIPv4();
        }

        if (ip.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return ip;
        }

        var bytes = ip.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes);
    }

    private bool VeioDoSite(HttpRequest pedido) =>
        pedido.Headers.TryGetValue(CabecalhoDoSegredo, out var enviado)
        && CryptographicOperations.FixedTimeEquals(Resumo(enviado.ToString()), _segredo);

    // O resumo iguala os tamanhos: sem ele, a comparação revelaria o comprimento do segredo.
    private static byte[] Resumo(string valor) => SHA256.HashData(Encoding.UTF8.GetBytes(valor));
}
