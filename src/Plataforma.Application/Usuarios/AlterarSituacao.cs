using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Acesso;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Validacao;

namespace Plataforma.Application.Usuarios;

/// <summary>
/// Ativa ou desativa a conta. Desativar derruba as sessões na hora, mesmo as do último diretor de uma
/// equipe: cortar um acesso não pode esperar.
/// </summary>
public sealed class AlterarSituacao(
    IBanco banco,
    IUsuarioAtual atual,
    ConsultarPessoas consultar,
    Sessoes sessoes,
    IValidator<MudarSituacao> validador)
{
    public async Task<Result<UsuarioDaEmpresa>> ExecutarAsync(
        Guid usuarioId, MudarSituacao dados, CancellationToken cancelamento)
    {
        if (!await banco.Usuarios.AnyAsync(u => u.Id == usuarioId, cancelamento))
        {
            return FalhasDePessoa.NaoExiste;
        }

        if (validador.Conferir(dados) is { } invalida)
        {
            return invalida;
        }

        if (dados.Ativo == true)
        {
            var pessoa = await banco.Usuarios.SingleAsync(u => u.Id == usuarioId, cancelamento);
            pessoa.Ativar();
            await banco.SaveChangesAsync(cancelamento);
        }
        else if (usuarioId == atual.Id)
        {
            return FalhasDePessoa.PropriaConta;
        }
        else
        {
            await sessoes.EncerrarTodasAsync(usuarioId, DesativarAsync, cancelamento);
        }

        return await consultar.ObterAsync(usuarioId, cancelamento);

        async Task<bool> DesativarAsync()
        {
            var pessoa = await banco.Usuarios.SingleAsync(u => u.Id == usuarioId, cancelamento);
            pessoa.Desativar();
            await banco.SaveChangesAsync(cancelamento);
            return true;
        }
    }
}
