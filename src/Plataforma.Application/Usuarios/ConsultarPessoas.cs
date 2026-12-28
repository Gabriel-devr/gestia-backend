using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Equipes;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Usuarios;

/// <summary>Lê as pessoas da empresa no formato das respostas.</summary>
public sealed class ConsultarPessoas(IBanco banco)
{
    /// <summary>Todas, por nome, incluindo as desativadas e o próprio Admin.</summary>
    public async Task<IReadOnlyList<UsuarioDaEmpresa>> ListarAsync(CancellationToken cancelamento) =>
        await Ver(banco.Usuarios.OrderBy(u => u.Nome).ThenBy(u => u.Id)).ToListAsync(cancelamento);

    /// <summary>Quem pode ser escolhido para uma equipe, por nome.</summary>
    public async Task<IReadOnlyList<PessoaDaEmpresa>> ListarOpcoesAsync(
        CancellationToken cancelamento) =>
        await banco.PodemEntrarEmEquipe()
            .OrderBy(u => u.Nome)
            .ThenBy(u => u.Id)
            .Select(u => new PessoaDaEmpresa(u.Id, u.Nome, u.Email))
            .ToListAsync(cancelamento);

    public Task<UsuarioDaEmpresa> ObterAsync(Guid usuarioId, CancellationToken cancelamento) =>
        Ver(banco.Usuarios.Where(u => u.Id == usuarioId)).SingleAsync(cancelamento);

    private IQueryable<UsuarioDaEmpresa> Ver(IQueryable<Usuario> pessoas)
    {
        var abertos = banco.VinculosAbertos();
        return pessoas.Select(u => new UsuarioDaEmpresa(
            u.Id,
            u.Nome,
            u.Email,
            u.PapelSistema == PapelSistema.Admin ? PapelNaEmpresa.Admin : PapelNaEmpresa.Usuario,
            u.Ativo,
            u.CriadoEm,
            abertos.Where(m => m.UsuarioId == u.Id)
                .OrderBy(m => m.Papel == PapelEquipe.Diretor ? 0 : 1)
                .ThenBy(m => m.Equipe.Nome)
                .ThenBy(m => m.EquipeId)
                .Select(m => new EquipeDoUsuario(m.EquipeId, m.Equipe.Nome, m.Papel))
                .ToList()));
    }
}
