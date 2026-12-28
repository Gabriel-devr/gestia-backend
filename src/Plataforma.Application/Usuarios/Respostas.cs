using Plataforma.Application.Equipes;

namespace Plataforma.Application.Usuarios;

/// <summary>Papéis de quem tem empresa. O dono da plataforma não aparece em nenhuma.</summary>
public enum PapelNaEmpresa
{
    Admin,
    Usuario,
}

/// <param name="Equipes">Só os vínculos em aberto, com a direção primeiro.</param>
public sealed record UsuarioDaEmpresa(
    Guid Id,
    string Nome,
    string Email,
    PapelNaEmpresa PapelSistema,
    bool Ativo,
    DateTimeOffset CriadoEm,
    IReadOnlyList<EquipeDoUsuario> Equipes);

public sealed record PessoaDaEmpresa(Guid Id, string Nome, string Email);
