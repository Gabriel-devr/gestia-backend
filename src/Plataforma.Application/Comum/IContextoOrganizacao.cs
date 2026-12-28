namespace Plataforma.Application.Comum;

/// <summary>
/// Empresa que o filtro do banco usa neste escopo. Enquanto não for definida, nenhuma linha é lida.
/// </summary>
public interface IContextoOrganizacao
{
    Guid? OrganizacaoId { get; }

    /// <summary>Vale até o fim do escopo, que não pode trocar de empresa no meio.</summary>
    void Definir(Guid organizacaoId);
}
