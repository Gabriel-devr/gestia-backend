using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Acesso;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Equipes;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Usuarios;

/// <summary>Cria a conta de uma pessoa, já em uma equipe. O Diretor só alcança as que dirige.</summary>
public sealed class CadastrarPessoa(
    IBanco banco,
    IUsuarioAtual atual,
    EquipeAtual equipeAtual,
    ConsultarPessoas consultar,
    ISenhas senhas,
    IRelogio relogio,
    IValidator<CadastrarMembro> validador)
{
    public async Task<Result<UsuarioDaEmpresa>> ExecutarAsync(
        CadastrarMembro dados, CancellationToken cancelamento)
    {
        if (validador.Conferir(dados) is { } invalida)
        {
            return invalida;
        }

        // A equipe vem no corpo, e a política da rota não tem como conferi-la.
        if (Leitura.Id(dados.EquipeId) is not { } equipeId
            || !await equipeAtual.CarregarAsync(equipeId, cancelamento))
        {
            return FalhasDeEquipe.NaoExiste;
        }

        if (atual.Papel != PapelSistema.Admin && equipeAtual.Papel != PapelEquipe.Diretor)
        {
            return FalhasDePessoa.EquipeQueNaoDirige;
        }

        if (await banco.EmailEmUsoAsync(dados.Email, cancelamento))
        {
            return Repeticoes.Email;
        }

        var agora = relogio.Agora;
        var pessoa = new Usuario(
            equipeAtual.Equipe.OrganizacaoId,
            dados.Nome!,
            dados.Email!,
            PapelSistema.Usuario,
            agora);
        pessoa.DefinirSenha(senhas.GerarHash(dados.Senha!));
        banco.Usuarios.Add(pessoa);
        banco.MembrosEquipe.Add(new MembroEquipe(
            equipeId, pessoa.Id, Leitura.Opcao<PapelEquipe>(dados.Papel)!.Value, agora));
        // Pessoa e vínculo vão em um salvamento só, que já é uma transação.
        if (await banco.SalvarOuRecusarAsync(cancelamento) is { } repetido)
        {
            return repetido;
        }

        return await consultar.ObterAsync(pessoa.Id, cancelamento);
    }
}
