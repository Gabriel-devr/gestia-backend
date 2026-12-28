using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Acesso;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Validacao;

namespace Plataforma.Application.Usuarios;

/// <summary>Troca a senha de outra pessoa e encerra as sessões e os links abertos dela.</summary>
public sealed class TrocarSenhaDeOutro(
    IBanco banco,
    IUsuarioAtual atual,
    ISenhas senhas,
    Sessoes sessoes,
    IRelogio relogio,
    IValidator<TrocarSenha> validador)
{
    public async Task<Result> ExecutarAsync(
        Guid usuarioId, TrocarSenha dados, CancellationToken cancelamento)
    {
        if (!await banco.Usuarios.AnyAsync(u => u.Id == usuarioId, cancelamento))
        {
            return FalhasDePessoa.NaoExiste;
        }

        if (usuarioId == atual.Id)
        {
            return FalhasDePessoa.PropriaSenha;
        }

        if (!await banco.SenhasAoAlcanceDe(atual).AnyAsync(u => u.Id == usuarioId, cancelamento))
        {
            return FalhasDePessoa.SenhaForaDoAlcance;
        }

        if (validador.Conferir(dados) is { } invalida)
        {
            return invalida;
        }

        var hash = senhas.GerarHash(dados.NovaSenha!);
        await sessoes.EncerrarTodasAsync(usuarioId, TrocarAsync, cancelamento);
        return Result.Ok;

        async Task<bool> TrocarAsync()
        {
            await banco.TokensRedefinicaoSenha.EncerrarAbertosAsync(
                usuarioId, relogio.Agora, cancelamento);
            var pessoa = await banco.Usuarios.SingleAsync(u => u.Id == usuarioId, cancelamento);
            pessoa.DefinirSenha(hash);
            await banco.SaveChangesAsync(cancelamento);
            return true;
        }
    }
}
