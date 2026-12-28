using Plataforma.Application.Banco;
using Plataforma.Domain.Equipes;

namespace Plataforma.Application.Equipes;

public static class Vinculos
{
    /// <summary>Vínculos de quem está hoje em uma equipe.</summary>
    public static IQueryable<MembroEquipe> VinculosAbertos(this IBanco banco) =>
        banco.MembrosEquipe.Where(m => m.SaiuEm == null);

    /// <summary>Vínculos de quem dirige hoje uma equipe, com a conta ativa ou não.</summary>
    public static IQueryable<MembroEquipe> Direcoes(this IBanco banco) =>
        banco.VinculosAbertos().Where(m => m.Papel == PapelEquipe.Diretor);
}
