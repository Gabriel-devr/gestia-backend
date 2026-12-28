using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Tests.Apoio;

/// <summary>Uma empresa só do teste, com pessoas que conseguem entrar.</summary>
public sealed class EmpresaDeTeste(ApiComBanco api, Usuario admin)
{
    public Guid Id { get; } = admin.OrganizacaoId!.Value;

    public Usuario Admin { get; } = admin;

    public async Task<Usuario> PessoaAsync(string nome, bool ativa = true)
    {
        var pessoa = ApiComBanco.NovaPessoa(Id, nome, ativa);
        await api.Banco.GravarAsync(pessoa);
        return pessoa;
    }

    /// <summary>Equipe com os membros informados, todos com a entrada em <see cref="Exemplos.Agora"/>.</summary>
    public async Task<Guid> EquipeAsync(
        string nome, params (Usuario Pessoa, PapelEquipe Papel)[] membros)
    {
        var equipe = new Equipe(Id, nome, null, Exemplos.Agora);
        await api.Banco.GravarAsync(
        [
            equipe,
            .. membros.Select(
                m => new MembroEquipe(equipe.Id, m.Pessoa.Id, m.Papel, Exemplos.Agora)),
        ]);
        return equipe.Id;
    }
}
