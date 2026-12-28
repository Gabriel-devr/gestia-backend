using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;
using Plataforma.Application.Assistente;
using Plataforma.Domain.Documentos;
using Plataforma.Infrastructure.Banco;

namespace Plataforma.Infrastructure.Assistente;

/// <remarks>
/// Compara a pergunta com todos os blocos da equipe, sem índice aproximado: ele procuraria em todas as
/// empresas antes de filtrar, e poderia devolver menos blocos do que existem.
/// </remarks>
internal sealed class BuscaDeBlocos(PlataformaDbContext banco) : IBuscaDeBlocos
{
    public async Task<IReadOnlyList<BlocoProximo>> ProcurarAsync(
        Guid equipeId, float[] pergunta, int quantos, CancellationToken cancelamento)
    {
        var vetor = new Vector(pergunta);
        // A empresa entra pelo filtro do contexto. A coluna é float[] no domínio, e a distância é do banco.
        return await banco.BlocosBusca
            .Where(b => b.EquipeId == equipeId
                && b.Documento.Status == StatusDocumento.Vigente
                && b.Documento.StatusIndexacao == StatusIndexacao.Indexado)
            .Select(b => new { b.Id, Distancia = ((Vector)(object)b.Embedding).CosineDistance(vetor) })
            .OrderBy(b => b.Distancia).ThenBy(b => b.Id)
            .Take(quantos)
            .Select(b => new BlocoProximo(b.Id, b.Distancia))
            .ToListAsync(cancelamento);
    }
}
