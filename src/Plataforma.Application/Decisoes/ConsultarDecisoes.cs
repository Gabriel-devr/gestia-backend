using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Equipes;
using Plataforma.Application.Fontes;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Decisoes;

namespace Plataforma.Application.Decisoes;

/// <summary>Lê as decisões da equipe do endereço, com as fontes de cada uma.</summary>
public sealed class ConsultarDecisoes(IBanco banco, EquipeAtual equipeAtual, MontarFontes montar)
{
    /// <summary>
    /// Da mais recente para a mais antiga. Filtro vazio não filtra, e um valor desconhecido não acha nada.
    /// </summary>
    public async Task<IReadOnlyList<DecisaoDaEquipe>> ListarAsync(
        string? status, string? propostaPorId, CancellationToken cancelamento)
    {
        var decisoes = DaEquipe();
        if (!string.IsNullOrEmpty(status))
        {
            if (Leitura.Opcao<StatusDecisao>(status) is not { } procurado)
            {
                return [];
            }

            decisoes = decisoes.Where(d => d.Status == procurado);
        }

        if (!string.IsNullOrEmpty(propostaPorId))
        {
            if (Leitura.Id(propostaPorId) is not { } pessoa)
            {
                return [];
            }

            decisoes = decisoes.Where(d => d.PropostaPorId == pessoa);
        }

        return await VerAsync(
            decisoes.OrderByDescending(d => d.CriadoEm).ThenBy(d => d.Id), cancelamento);
    }

    /// <summary>As que esperam avaliação, da mais antiga para a mais recente.</summary>
    public async Task<IReadOnlyList<DecisaoDaEquipe>> ListarPendentesAsync(
        CancellationToken cancelamento) =>
        await VerAsync(
            DaEquipe().Where(d => d.Status == StatusDecisao.AguardandoAprovacao)
                .OrderBy(d => d.CriadoEm).ThenBy(d => d.Id),
            cancelamento);

    public async Task<Result<DecisaoDaEquipe>> ObterAsync(
        Guid decisaoId, CancellationToken cancelamento) =>
        await VerAsync(DaEquipe().Where(d => d.Id == decisaoId), cancelamento) is [var decisao]
            ? decisao
            : FalhasDeDecisao.NaoExiste;

    /// <summary>Toda decisão é procurada dentro da equipe, para o id sozinho não abrir a de outra.</summary>
    public Task<Decisao?> AcharAsync(Guid decisaoId, CancellationToken cancelamento) =>
        DaEquipe().SingleOrDefaultAsync(d => d.Id == decisaoId, cancelamento);

    private IQueryable<Decisao> DaEquipe()
    {
        var equipeId = equipeAtual.Equipe.Id;
        return banco.Decisoes.Where(d => d.EquipeId == equipeId);
    }

    private async Task<List<DecisaoDaEquipe>> VerAsync(
        IQueryable<Decisao> decisoes, CancellationToken cancelamento)
    {
        var linhas = await decisoes
            .Select(d => new
            {
                d.Id,
                d.EquipeId,
                EquipeNome = d.Equipe.Nome,
                d.Titulo,
                d.Contexto,
                d.Alternativas,
                d.Justificativa,
                d.Status,
                PropostaPor = new Pessoa(d.PropostaPorId, d.PropostaPor.Nome),
                AvaliadaPor = d.AvaliadaPor == null
                    ? null
                    : new Pessoa(d.AvaliadaPor.Id, d.AvaliadaPor.Nome),
                d.AvaliadaEm,
                d.ComentarioAvaliacao,
                d.ConsultaOrigemId,
                TrechoIds = d.Fontes.OrderBy(f => f.Ordem).Select(f => f.TrechoId).ToList(),
                d.CriadoEm,
            })
            .ToListAsync(cancelamento);
        var fontes = await montar.ExecutarAsync(
            [.. linhas.SelectMany(l => l.TrechoIds)], cancelamento);
        return
        [
            .. linhas.Select(l => new DecisaoDaEquipe(
                l.Id,
                l.EquipeId,
                l.EquipeNome,
                l.Titulo,
                l.Contexto,
                l.Alternativas,
                l.Justificativa,
                l.Status,
                l.PropostaPor,
                l.AvaliadaPor,
                l.AvaliadaEm,
                l.ComentarioAvaliacao,
                l.ConsultaOrigemId,
                [.. l.TrechoIds.Select(t => fontes[t])],
                l.CriadoEm)),
        ];
    }
}
