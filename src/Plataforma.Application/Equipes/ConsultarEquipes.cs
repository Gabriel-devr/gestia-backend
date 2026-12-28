using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Usuarios;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Equipes;

/// <summary>Lê equipes e membros no formato das respostas.</summary>
public sealed class ConsultarEquipes(IBanco banco, IUsuarioAtual atual)
{
    /// <summary>Todas as da empresa para o Admin; para os outros, as que a pessoa dirige.</summary>
    public async Task<IReadOnlyList<EquipeResumo>> ListarAsync(CancellationToken cancelamento)
    {
        var abertos = banco.VinculosAbertos();
        var direcoes = banco.Direcoes();
        var equipes = atual.Papel == PapelSistema.Admin
            ? banco.Equipes
            : banco.Equipes.Where(
                e => direcoes.Any(d => d.EquipeId == e.Id && d.UsuarioId == atual.Id));
        return await equipes
            .OrderBy(e => e.Nome)
            .ThenBy(e => e.Id)
            .Select(e => new EquipeResumo(
                e.Id,
                e.Nome,
                e.Descricao,
                e.Ativa,
                direcoes.Where(d => d.EquipeId == e.Id)
                    .OrderBy(d => d.Usuario.Nome)
                    .ThenBy(d => d.UsuarioId)
                    .Select(d => new Pessoa(d.UsuarioId, d.Usuario.Nome))
                    .ToList(),
                abertos.Count(m => m.EquipeId == e.Id)))
            .ToListAsync(cancelamento);
    }

    public async Task<EquipeDetalhe> DetalharAsync(Equipe equipe, CancellationToken cancelamento)
    {
        var membros = await ListarMembrosAsync(equipe.Id, cancelamento);
        return new EquipeDetalhe(
            equipe.Id,
            equipe.Nome,
            equipe.Descricao,
            equipe.Ativa,
            [
                .. membros.Where(m => m.Papel == PapelEquipe.Diretor)
                    .Select(m => new Pessoa(m.UsuarioId, m.Nome)),
            ],
            membros.Count,
            membros);
    }

    /// <summary>A direção primeiro; em cada papel, por nome.</summary>
    public async Task<IReadOnlyList<Membro>> ListarMembrosAsync(
        Guid equipeId, CancellationToken cancelamento) =>
        await Ver(banco.VinculosAbertos()
                .Where(m => m.EquipeId == equipeId)
                .OrderBy(m => m.Papel == PapelEquipe.Diretor ? 0 : 1)
                .ThenBy(m => m.Usuario.Nome)
                .ThenBy(m => m.UsuarioId))
            .ToListAsync(cancelamento);

    public Task<Membro> ObterMembroAsync(
        Guid equipeId, Guid usuarioId, CancellationToken cancelamento) =>
        Ver(banco.MembrosEquipe.Where(m => m.EquipeId == equipeId && m.UsuarioId == usuarioId))
            .SingleAsync(cancelamento);

    private IQueryable<Membro> Ver(IQueryable<MembroEquipe> vinculos)
    {
        var aoAlcance = banco.SenhasAoAlcanceDe(atual);
        return vinculos.Select(m => new Membro(
            m.UsuarioId,
            m.Usuario.Nome,
            m.Usuario.Email,
            m.Papel,
            m.Usuario.Ativo,
            m.EntrouEm,
            aoAlcance.Any(u => u.Id == m.UsuarioId)));
    }
}
