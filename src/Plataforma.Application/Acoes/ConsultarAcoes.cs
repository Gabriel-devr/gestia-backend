using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Equipes;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Acoes;

namespace Plataforma.Application.Acoes;

/// <summary>Lê as ações da equipe do endereço, ou as de quem pede em todas as equipes. Por prazo.</summary>
public sealed class ConsultarAcoes(IBanco banco, EquipeAtual equipeAtual, IUsuarioAtual atual)
{
    /// <summary>As atribuídas a quem pede, só nas equipes de que ainda participa.</summary>
    public async Task<IReadOnlyList<AcaoDaEquipe>> ListarMinhasAsync(CancellationToken cancelamento)
    {
        var abertos = banco.VinculosAbertos();
        return await VerAsync(
            banco.Acoes.Where(a => a.ResponsavelId == atual.Id
                && abertos.Any(m => m.EquipeId == a.EquipeId && m.UsuarioId == atual.Id)),
            cancelamento);
    }

    /// <summary>Filtro vazio não filtra, e um valor desconhecido não acha nada.</summary>
    public async Task<IReadOnlyList<AcaoDaEquipe>> ListarAsync(
        string? status, string? responsavelId, CancellationToken cancelamento)
    {
        var acoes = DaEquipe();
        if (!string.IsNullOrEmpty(status))
        {
            if (Leitura.Opcao<StatusAcao>(status) is not { } procurado)
            {
                return [];
            }

            acoes = acoes.Where(a => a.Status == procurado);
        }

        if (!string.IsNullOrEmpty(responsavelId))
        {
            if (Leitura.Id(responsavelId) is not { } pessoa)
            {
                return [];
            }

            acoes = acoes.Where(a => a.ResponsavelId == pessoa);
        }

        return await VerAsync(acoes, cancelamento);
    }

    /// <summary>As atrasadas e as em andamento. Uma ação pode ser as duas coisas.</summary>
    public Task<List<AcaoDaEquipe>> ListarParaAcompanharAsync(
        DateOnly hoje, CancellationToken cancelamento) =>
        VerAsync(
            DaEquipe().Where(a => a.Status == StatusAcao.EmAndamento
                || (a.Status == StatusAcao.Aberta && a.Prazo < hoje)),
            cancelamento);

    public async Task<AcaoDaEquipe> ObterAsync(Guid acaoId, CancellationToken cancelamento) =>
        (await VerAsync(DaEquipe().Where(a => a.Id == acaoId), cancelamento)).Single();

    /// <summary>Toda ação é procurada dentro da equipe, para o id sozinho não abrir a de outra.</summary>
    public Task<Acao?> AcharAsync(Guid acaoId, CancellationToken cancelamento) =>
        DaEquipe().SingleOrDefaultAsync(a => a.Id == acaoId, cancelamento);

    private IQueryable<Acao> DaEquipe()
    {
        var equipeId = equipeAtual.Equipe.Id;
        return banco.Acoes.Where(a => a.EquipeId == equipeId);
    }

    private static Task<List<AcaoDaEquipe>> VerAsync(
        IQueryable<Acao> acoes, CancellationToken cancelamento) =>
        acoes.OrderBy(a => a.Prazo).ThenBy(a => a.Id)
            .Select(a => new AcaoDaEquipe(
                a.Id,
                a.EquipeId,
                a.Equipe.Nome,
                a.Titulo,
                a.Descricao,
                a.Decisao == null ? null : new DecisaoDeOrigem(a.Decisao.Id, a.Decisao.Titulo),
                new Pessoa(a.ResponsavelId, a.Responsavel.Nome),
                new Pessoa(a.CriadaPorId, a.CriadaPor.Nome),
                a.Prazo,
                a.Status,
                a.ConcluidaEm,
                a.CriadoEm))
            .ToListAsync(cancelamento);
}
