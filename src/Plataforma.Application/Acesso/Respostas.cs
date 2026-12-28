using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Acesso;

public sealed record RespostaLogin(string Token, UsuarioLogado Usuario);

/// <param name="OrganizacaoId">Nulo só para o SuperAdmin.</param>
public sealed record UsuarioLogado(
    Guid Id, string Nome, string Email, PapelSistema PapelSistema, Guid? OrganizacaoId)
{
    public static UsuarioLogado De(Usuario usuario) => new(
        usuario.Id, usuario.Nome, usuario.Email, usuario.PapelSistema, usuario.OrganizacaoId);
}

/// <param name="OrganizacaoNome">Nulo só para o SuperAdmin.</param>
public sealed record UsuarioAtual(
    Guid Id,
    string Nome,
    string Email,
    PapelSistema PapelSistema,
    Guid? OrganizacaoId,
    string? OrganizacaoNome,
    IReadOnlyList<MinhaEquipe> Equipes);

public sealed record MinhaEquipe(Guid EquipeId, string Nome, PapelEquipe Papel, int TotalMembros);

/// <summary>Sessão recém-aberta ou renovada. O token de renovação só vai no cookie.</summary>
public sealed record SessaoAberta(
    RespostaLogin Resposta, string TokenDeRenovacao, TimeSpan ValidadeDaRenovacao);
