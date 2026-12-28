using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Domain.Equipes;

namespace Plataforma.Application.Acesso;

/// <summary>Quem está logado, com as equipes de que participa.</summary>
public sealed class ConsultarUsuarioAtual(IBanco banco, IUsuarioAtual atual)
{
    public async Task<UsuarioAtual> ExecutarAsync(CancellationToken cancelamento)
    {
        // Sem o filtro porque o SuperAdmin não tem empresa. A linha é sempre a da própria pessoa.
        var pessoa = await banco.Usuarios.IgnoreQueryFilters([Filtros.Organizacao])
            .Where(u => u.Id == atual.Id)
            .Select(u => new
            {
                u.Id,
                u.Nome,
                u.Email,
                u.PapelSistema,
                u.OrganizacaoId,
                OrganizacaoNome = u.Organizacao == null ? null : u.Organizacao.Nome,
            })
            .SingleAsync(cancelamento);
        var equipes = await banco.MembrosEquipe
            .Where(m => m.UsuarioId == atual.Id && m.SaiuEm == null)
            .OrderBy(m => m.Papel == PapelEquipe.Diretor ? 0 : 1)
            .ThenBy(m => m.Equipe.Nome)
            .ThenBy(m => m.EquipeId)
            .Select(m => new MinhaEquipe(
                m.EquipeId,
                m.Equipe.Nome,
                m.Papel,
                banco.MembrosEquipe.Count(o => o.EquipeId == m.EquipeId && o.SaiuEm == null)))
            .ToListAsync(cancelamento);

        return new UsuarioAtual(
            pessoa.Id,
            pessoa.Nome,
            pessoa.Email,
            pessoa.PapelSistema,
            pessoa.OrganizacaoId,
            pessoa.OrganizacaoNome,
            equipes);
    }
}
