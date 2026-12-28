using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Equipes;

namespace Plataforma.Application.Fontes;

/// <summary>Monta os trechos citados com o que a tela mostra deles.</summary>
public sealed class MontarFontes(IBanco banco)
{
    private const int Vizinhos = 3;

    /// <summary>Por id do trecho. São sempre dois comandos, seja qual for a quantidade.</summary>
    public async Task<IReadOnlyDictionary<Guid, TrechoFonte>> ExecutarAsync(
        IReadOnlyCollection<Guid> trechoIds, CancellationToken cancelamento)
    {
        if (trechoIds.Count == 0)
        {
            return new Dictionary<Guid, TrechoFonte>();
        }

        var ids = trechoIds.Distinct().ToArray();
        var fontes = await banco.TrechosDocumento.AsNoTracking()
            .Where(t => ids.Contains(t.Id))
            .Select(t => new
            {
                Trecho = t,
                t.Documento.Titulo,
                t.Documento.Tipo,
                t.Documento.Status,
                t.Documento.TotalPaginas,
                EnviadoPor = new Pessoa(t.Documento.EnviadoPorId, t.Documento.EnviadoPor.Nome),
                EnviadoEm = t.Documento.CriadoEm,
                SubstituidoPor = banco.Documentos
                    .Where(d => d.SubstituiDocumentoId == t.DocumentoId)
                    .Select(d => new Substituicao(d.Titulo, d.CriadoEm))
                    .SingleOrDefault(),
                // O título pode estar longe do trecho, em uma página longa.
                TituloAcima = banco.TrechosDocumento
                    .Where(a => a.DocumentoId == t.DocumentoId && a.Pagina == t.Pagina
                        && a.EhTitulo && a.Ordem < t.Ordem)
                    .OrderByDescending(a => a.Ordem)
                    .Select(a => new Vizinho(t.Id, a.Ordem, a.Conteudo))
                    .FirstOrDefault(),
            })
            .ToListAsync(cancelamento);
        var vizinhos = (await banco.TrechosDocumento
                .Where(t => ids.Contains(t.Id))
                .SelectMany(
                    t => banco.TrechosDocumento.Where(v =>
                        v.DocumentoId == t.DocumentoId && v.Pagina == t.Pagina && v.Id != t.Id
                        && v.Ordem >= t.Ordem - Vizinhos && v.Ordem <= t.Ordem + Vizinhos),
                    (t, v) => new Vizinho(t.Id, v.Ordem, v.Conteudo))
                .ToListAsync(cancelamento))
            .OrderBy(v => v.Ordem)
            .ToLookup(v => v.TrechoId);

        return fontes.ToDictionary(
            f => f.Trecho.Id,
            f => new TrechoFonte(
                f.Trecho.Id,
                f.Trecho.DocumentoId,
                f.Titulo,
                f.Tipo,
                f.Status,
                f.SubstituidoPor,
                f.EnviadoPor,
                f.EnviadoEm,
                f.Trecho.Pagina,
                // Só documento indexado tem trechos, e ele sempre sabe quantas páginas tem.
                f.TotalPaginas ?? f.Trecho.Pagina,
                f.Trecho.Secao,
                f.Trecho.Conteudo,
                Antes(vizinhos[f.Trecho.Id].Where(v => v.Ordem < f.Trecho.Ordem), f.TituloAcima),
                [.. vizinhos[f.Trecho.Id].Where(v => v.Ordem > f.Trecho.Ordem).Select(v => v.Conteudo)]));
    }

    /// <summary>O título mais próximo e, entre ele e o trecho, os parágrafos mais próximos.</summary>
    private static List<string> Antes(IEnumerable<Vizinho> anteriores, Vizinho? titulo) =>
    [
        .. titulo is null ? [] : new[] { titulo.Conteudo },
        .. anteriores.Where(v => titulo is null || v.Ordem > titulo.Ordem)
            .TakeLast(titulo is null ? Vizinhos : Vizinhos - 1)
            .Select(v => v.Conteudo),
    ];

    private sealed record Vizinho(Guid TrechoId, int Ordem, string Conteudo);
}
