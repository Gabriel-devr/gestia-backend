using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Usuarios;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Equipes;

/// <summary>Cria a equipe já com os membros. O Diretor que cria entra dirigindo; o Admin não entra.</summary>
public sealed class FormarEquipe(
    IBanco banco,
    IUsuarioAtual atual,
    ConsultarEquipes consultar,
    IRelogio relogio,
    IValidator<CriarEquipe> validador)
{
    public async Task<Result<EquipeDetalhe>> ExecutarAsync(
        CriarEquipe dados, CancellationToken cancelamento)
    {
        if (validador.Conferir(dados) is { } invalida)
        {
            return invalida;
        }

        if (await banco.NomeDeEquipeEmUsoAsync(dados.Nome, exceto: null, cancelamento))
        {
            return Repeticoes.NomeDeEquipe;
        }

        var (papeis, recusa) = await LerMembrosAsync(dados.Membros ?? [], cancelamento);
        if (recusa is not null)
        {
            return recusa;
        }

        var agora = relogio.Agora;
        var equipe = new Equipe(atual.OrganizacaoId!.Value, dados.Nome!, dados.Descricao, agora);
        banco.Equipes.Add(equipe);
        banco.MembrosEquipe.AddRange(
            papeis.Select(p => new MembroEquipe(equipe.Id, p.Key, p.Value, agora)));
        if (await banco.SalvarOuRecusarAsync(cancelamento) is { } repetido)
        {
            return repetido;
        }

        return await consultar.DetalharAsync(equipe, cancelamento);
    }

    private async Task<(Dictionary<Guid, PapelEquipe> Papeis, Falha? Recusa)> LerMembrosAsync(
        IReadOnlyList<AdicionarMembro?> membros, CancellationToken cancelamento)
    {
        var papeis = new Dictionary<Guid, PapelEquipe>();
        foreach (var membro in membros)
        {
            var id = Leitura.Id(membro?.UsuarioId);
            // O papel de quem cria não depende do que veio na lista.
            if (id is not null && id == atual.Id)
            {
                continue;
            }

            if (id is not { } pessoa
                || Leitura.Opcao<PapelEquipe>(membro?.Papel) is not { } papel)
            {
                return (papeis, MembrosInvalidos);
            }

            // Pessoa repetida fica com o papel da última entrada.
            papeis[pessoa] = papel;
        }

        Guid[] ids = [.. papeis.Keys];
        var aceitas = await banco.PodemEntrarEmEquipe()
            .CountAsync(u => ids.Contains(u.Id), cancelamento);
        if (aceitas != ids.Length)
        {
            return (papeis, MembrosInvalidos);
        }

        if (atual.Papel != PapelSistema.Admin)
        {
            papeis[atual.Id!.Value] = PapelEquipe.Diretor;
        }

        // Empresa nova ainda não tem quem dirigir, e a pessoa só pode ser cadastrada em uma equipe.
        return !papeis.ContainsValue(PapelEquipe.Diretor)
            && await banco.PodemEntrarEmEquipe().AnyAsync(cancelamento)
                ? (papeis, SemDiretor)
                : (papeis, null);
    }

    private static readonly Falha MembrosInvalidos =
        Falha.DeCampos(("membros", "Escolha só pessoas ativas da empresa."));

    private static readonly Falha SemDiretor =
        Falha.DeCampos(("membros", "Inclua ao menos um diretor na equipe."));
}
