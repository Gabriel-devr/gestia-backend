using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Plataforma.Application.Comum;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Api.Seguranca;

/// <summary>Quem faz o pedido, lido do token de acesso já conferido.</summary>
public sealed class UsuarioDoPedido : IUsuarioAtual
{
    public Guid? Id { get; private set; }

    public PapelSistema? Papel { get; private set; }

    public Guid? OrganizacaoId { get; private set; }

    /// <summary>
    /// Preenche quem pede e limita o banco à empresa dele, antes de a autorização rodar.
    /// </summary>
    /// <remarks>
    /// Rota pública fica sem ninguém, mesmo que o site mande junto o token de uma sessão antiga: entrar
    /// com outra conta não pode herdar a empresa da anterior.
    /// </remarks>
    public static Task IdentificarAsync(HttpContext contexto, RequestDelegate proximo)
    {
        if (contexto.User.Identity?.IsAuthenticated == true
            && contexto.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is null)
        {
            var servicos = contexto.RequestServices;
            var usuario = servicos.GetRequiredService<UsuarioDoPedido>();
            usuario.Ler(contexto.User);
            if (usuario.OrganizacaoId is { } empresa)
            {
                servicos.GetRequiredService<IContextoOrganizacao>().Definir(empresa);
            }
        }

        return proximo(contexto);
    }

    private void Ler(ClaimsPrincipal quem)
    {
        Id = quem.LerId(Declaracoes.Usuario);
        OrganizacaoId = quem.LerId(Declaracoes.Organizacao);
        Papel = Enum.TryParse<PapelSistema>(quem.FindFirst(Declaracoes.Papel)?.Value, out var papel)
            ? papel
            : null;
    }
}
