using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Validacao;

namespace Plataforma.Application.Acesso;

/// <summary>Troca a senha pelo link recebido e encerra as sessões da pessoa.</summary>
public sealed class RedefinirSenha(
    IBanco banco,
    ISenhas senhas,
    Sessoes sessoes,
    IRelogio relogio,
    IValidator<RedefinirSenhaComToken> validador)
{
    public async Task<Result> ExecutarAsync(
        RedefinirSenhaComToken dados, CancellationToken cancelamento)
    {
        if (validador.Conferir(dados) is { } invalida)
        {
            return invalida;
        }

        var resumo = TokenOpaco.Resumir(dados.Token);
        var agora = relogio.Agora;
        var tokens = banco.TokensRedefinicaoSenha.IgnoreQueryFilters([Filtros.Organizacao]);
        var usuarioId = await tokens
            .Where(t => t.TokenHash == resumo && t.UsadoEm == null && t.ExpiraEm > agora)
            .Select(t => (Guid?)t.UsuarioId)
            .SingleOrDefaultAsync(cancelamento);
        if (usuarioId is not { } id)
        {
            return FalhasDeAcesso.LinkVencido;
        }

        var hash = senhas.GerarHash(dados.NovaSenha!);
        var trocou = await sessoes.EncerrarTodasAsync(id, TrocarAsync, cancelamento);
        return trocou ? Result.Ok : FalhasDeAcesso.LinkVencido;

        async Task<bool> TrocarAsync()
        {
            if (!await tokens.UsarAsync(resumo, agora, cancelamento))
            {
                return false;
            }

            // Os outros links pedidos antes deixam de valer.
            await tokens.Where(t => t.UsuarioId == id && t.UsadoEm == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsadoEm, agora), cancelamento);
            var usuario = await banco.Usuarios.IgnoreQueryFilters([Filtros.Organizacao])
                .SingleAsync(u => u.Id == id, cancelamento);
            usuario.DefinirSenha(hash);
            await banco.SaveChangesAsync(cancelamento);
            return true;
        }
    }
}
