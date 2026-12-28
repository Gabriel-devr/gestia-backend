using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Indexacao;
using Plataforma.Domain.Documentos;
using Plataforma.Infrastructure.Banco;

namespace Plataforma.Infrastructure.Indexacao;

/// <remarks>
/// Os comandos vão direto ao banco. Eles não passam pela auditoria, que não registra passos da indexação.
/// </remarks>
internal sealed class FilaDeIndexacao(PlataformaDbContext banco, IRelogio relogio) : IFilaDeIndexacao
{
    public Task<int> EncerrarEsgotadosAsync(CancellationToken cancelamento)
    {
        var agora = relogio.Agora;
        return banco.Documentos.IgnoreQueryFilters([Filtros.Organizacao])
            .Where(d => d.StatusIndexacao == StatusIndexacao.Processando
                && d.IndexarAPartirDe <= agora
                && d.TentativasIndexacao >= CicloDeIndexacao.MaximoDeTentativas)
            .ExecuteUpdateAsync(
                s => s.SetProperty(d => d.StatusIndexacao, StatusIndexacao.Erro)
                    .SetProperty(d => d.ErroIndexacao, CicloDeIndexacao.NaoTerminou)
                    .SetProperty(d => d.IndexarAPartirDe, (DateTimeOffset?)null),
                cancelamento);
    }

    /// <summary>
    /// Um comando só, que olha todas as empresas. Quem está sendo pego por outro worker é pulado, em vez
    /// de esperado.
    /// </summary>
    public async Task<Reserva?> PegarAsync(CancellationToken cancelamento)
    {
        var agora = relogio.Agora;
        var ate = agora + Reserva.Duracao;
        var pegos = await banco.Database.SqlQuery<Pego>(
            $"""
            UPDATE gestia."Documento" d
            SET "StatusIndexacao" = 'Processando',
                "IndexarAPartirDe" = {ate},
                "TentativasIndexacao" = d."TentativasIndexacao" + 1
            FROM gestia."Equipe" e
            WHERE e."Id" = d."EquipeId"
              AND d."Id" = (
                SELECT "Id" FROM gestia."Documento"
                WHERE "StatusIndexacao" IN ('Pendente', 'Processando')
                  AND "IndexarAPartirDe" <= {agora}
                  AND "TentativasIndexacao" < {CicloDeIndexacao.MaximoDeTentativas}
                ORDER BY "IndexarAPartirDe", "Id"
                FOR UPDATE SKIP LOCKED
                LIMIT 1)
            RETURNING d."Id" AS "DocumentoId", e."OrganizacaoId", d."CriadoEm" AS "EnviadoEm",
              d."IndexarAPartirDe" AS "Ate", d."TentativasIndexacao" AS "Tentativa"
            """).ToListAsync(cancelamento);
        return pegos is [var p]
            ? new Reserva(p.DocumentoId, p.OrganizacaoId, p.EnviadoEm, p.Ate, p.Tentativa)
            : null;
    }

    public async Task<bool> RenovarAsync(Reserva reserva, CancellationToken cancelamento)
    {
        var ate = NoBanco(relogio.Agora + Reserva.Duracao);
        // Sem cancelamento: a hora nova precisa ser conhecida para a reserva poder ser devolvida.
        var renovou = await DaReserva(reserva).ExecuteUpdateAsync(
            s => s.SetProperty(d => d.IndexarAPartirDe, ate), CancellationToken.None) == 1;
        if (renovou)
        {
            reserva.Renovar(ate);
        }

        cancelamento.ThrowIfCancellationRequested();
        return renovou;
    }

    public async Task<bool> ConcluirAsync(
        Reserva reserva, int totalPaginas, CancellationToken cancelamento)
    {
        var agora = relogio.Agora;
        return await DaReserva(reserva).ExecuteUpdateAsync(
            s => s.SetProperty(d => d.StatusIndexacao, StatusIndexacao.Indexado)
                .SetProperty(d => d.TotalPaginas, totalPaginas)
                .SetProperty(d => d.IndexadoEm, agora)
                .SetProperty(d => d.IndexarAPartirDe, (DateTimeOffset?)null),
            cancelamento) == 1;
    }

    public async Task<bool> DevolverAsync(
        Reserva reserva, TimeSpan espera, bool contarTentativa, CancellationToken cancelamento)
    {
        var quando = relogio.Agora + espera;
        var devolvidas = (short)(contarTentativa ? 0 : 1);
        return await DaReserva(reserva).ExecuteUpdateAsync(
            s => s.SetProperty(d => d.StatusIndexacao, StatusIndexacao.Pendente)
                .SetProperty(d => d.IndexarAPartirDe, quando)
                .SetProperty(d => d.TentativasIndexacao, d => d.TentativasIndexacao - devolvidas),
            cancelamento) == 1;
    }

    public async Task<bool> RecusarAsync(
        Reserva reserva, string motivo, CancellationToken cancelamento) =>
        await DaReserva(reserva).ExecuteUpdateAsync(
            s => s.SetProperty(d => d.StatusIndexacao, StatusIndexacao.Erro)
                .SetProperty(d => d.ErroIndexacao, motivo)
                .SetProperty(d => d.IndexarAPartirDe, (DateTimeOffset?)null),
            cancelamento) == 1;

    private IQueryable<Documento> DaReserva(Reserva reserva) => banco.Documentos.Where(
        d => d.Id == reserva.DocumentoId
            && d.StatusIndexacao == StatusIndexacao.Processando
            && d.IndexarAPartirDe == reserva.Ate);

    /// <summary>O banco guarda microssegundos. Sem o corte, a reserva não seria reconhecida depois.</summary>
    private static DateTimeOffset NoBanco(DateTimeOffset instante) =>
        instante.AddTicks(-(instante.Ticks % TimeSpan.TicksPerMicrosecond));

    private sealed record Pego(
        Guid DocumentoId,
        Guid OrganizacaoId,
        DateTimeOffset EnviadoEm,
        DateTimeOffset Ate,
        short Tentativa);
}
