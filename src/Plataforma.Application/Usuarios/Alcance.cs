using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Equipes;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Usuarios;

/// <summary>Regras sobre quem pode o quê com as pessoas da empresa, na forma de consulta.</summary>
public static class Alcance
{
    /// <summary>O Admin fica de fora porque já alcança todas as equipes.</summary>
    public static IQueryable<Usuario> PodemEntrarEmEquipe(this IBanco banco) =>
        banco.Usuarios.Where(u => u.Ativo && u.PapelSistema == PapelSistema.Usuario);

    /// <summary>
    /// De quem esta pessoa pode trocar a senha. O Admin, de todos os outros. O Diretor, só dos
    /// colaboradores das equipes que dirige, e nunca de quem também dirige alguma: com a senha nova, ele
    /// poderia agir na outra equipe.
    /// </summary>
    public static IQueryable<Usuario> SenhasAoAlcanceDe(this IBanco banco, IUsuarioAtual quem)
    {
        var outros = banco.Usuarios.Where(u => u.Id != quem.Id);
        if (quem.Papel == PapelSistema.Admin)
        {
            return outros;
        }

        var direcoes = banco.Direcoes();
        var colaboracoes = banco.VinculosAbertos().Where(m => m.Papel == PapelEquipe.Colaborador);
        return outros
            .Where(u => !direcoes.Any(d => d.UsuarioId == u.Id))
            .Where(u => colaboracoes.Any(c => c.UsuarioId == u.Id
                && direcoes.Any(d => d.EquipeId == c.EquipeId && d.UsuarioId == quem.Id)));
    }
}
