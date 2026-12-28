using Plataforma.Domain.Organizacoes;

namespace Plataforma.Application.Empresas;

/// <summary>O que o dono da plataforma vê de uma empresa: cadastro e contadores, nunca o conteúdo.</summary>
/// <param name="Cnpj">Com a pontuação.</param>
/// <param name="TotalUsuarios">Inclui o Admin e quem está com a conta desativada.</param>
/// <param name="TotalDocumentos">Todos, também os revogados e os substituídos.</param>
public sealed record EmpresaDaPlataforma(
    Guid Id,
    string Nome,
    string Cnpj,
    StatusOrganizacao Status,
    DateTimeOffset CriadoEm,
    int TotalUsuarios,
    int TotalDocumentos,
    int ConsultasNoMes);
