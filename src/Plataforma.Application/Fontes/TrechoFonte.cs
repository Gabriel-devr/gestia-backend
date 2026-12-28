using Plataforma.Application.Equipes;
using Plataforma.Domain.Documentos;

namespace Plataforma.Application.Fontes;

/// <summary>Trecho usado como evidência, com o que a tela mostra dele.</summary>
/// <param name="Vigencia">Situação do documento hoje, que pode ter mudado depois da resposta.</param>
/// <param name="SubstituidoPor">A versão que tomou o lugar do documento, se houver.</param>
/// <param name="Secao">Onde o trecho está na página, como "seção 4.3".</param>
/// <param name="Antes">Até três, na mesma página. O primeiro é o título, se houver.</param>
/// <param name="Depois">Até três, na mesma página.</param>
public record TrechoFonte(
    Guid TrechoId,
    Guid DocumentoId,
    string DocumentoTitulo,
    TipoDocumento Tipo,
    StatusDocumento Vigencia,
    Substituicao? SubstituidoPor,
    Pessoa EnviadoPor,
    DateTimeOffset EnviadoEm,
    int Pagina,
    int TotalPaginas,
    string? Secao,
    string Trecho,
    IReadOnlyList<string> Antes,
    IReadOnlyList<string> Depois);

public sealed record Substituicao(string Titulo, DateTimeOffset Em);
