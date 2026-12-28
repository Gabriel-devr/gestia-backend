using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Acesso;

/// <summary>Troca o token de renovação por outro da mesma sessão, com um token de acesso novo.</summary>
public sealed class RenovarSessao(
    IBanco banco, Sessoes sessoes, IRelogio relogio, ILogger<RenovarSessao> log)
{
    public async Task<Result<SessaoAberta>> ExecutarAsync(
        string? token, CancellationToken cancelamento)
    {
        if (string.IsNullOrEmpty(token))
        {
            return FalhasDeAcesso.SemSessao;
        }

        var resumo = TokenOpaco.Resumir(token);
        var origem = await Tokens()
            .Where(t => t.TokenHash == resumo)
            .Select(t => new { t.UsuarioId, t.FamiliaId })
            .SingleOrDefaultAsync(cancelamento);
        if (origem is null)
        {
            return FalhasDeAcesso.SemSessao;
        }

        var (sessao, reusado) = await TrocarAsync(
            resumo, origem.UsuarioId, origem.FamiliaId, cancelamento);
        if (reusado)
        {
            // Fora da transação anterior: trocar a trava compartilhada pela exclusiva dentro dela poria dois
            // pedidos iguais à espera um do outro. Sem cancelamento: quem copiou o token não pode evitar o
            // encerramento fechando a conexão.
            await sessoes.EncerrarAsync(origem.FamiliaId, CancellationToken.None);
            log.LogWarning(
                "Token de renovação reusado: a sessão {SessaoId} de {UsuarioId} foi encerrada.",
                origem.FamiliaId, origem.UsuarioId);
        }

        return sessao is null ? FalhasDeAcesso.SemSessao : sessao;
    }

    private async Task<(SessaoAberta? Sessao, bool Reusado)> TrocarAsync(
        string resumo, Guid usuarioId, Guid sessaoId, CancellationToken cancelamento)
    {
        await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
        await banco.TravarUsuarioAsync(usuarioId, TravaDeUsuario.Compartilhada, cancelamento);
        var usuario = await banco.Usuarios.IgnoreQueryFilters([Filtros.Organizacao])
            .AsNoTracking()
            .Include(u => u.Organizacao)
            .SingleAsync(u => u.Id == usuarioId, cancelamento);

        // Antes da troca, para não gastar o token: a suspensão da empresa pode ser desfeita.
        if (!usuario.Ativo || usuario.Organizacao?.Status == StatusOrganizacao.Suspensa)
        {
            return (null, false);
        }

        var agora = relogio.Agora;
        if (!await Tokens().UsarAsync(resumo, agora, cancelamento))
        {
            var atual = await Tokens().SingleAsync(t => t.TokenHash == resumo, cancelamento);
            var situacao = atual.SituacaoEm(agora);
            if (situacao != SituacaoRefreshToken.TrocadoAgora)
            {
                return (null, situacao == SituacaoRefreshToken.Reusado);
            }
        }

        var sessao = sessoes.Continuar(usuario, sessaoId);
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return (sessao, false);
    }

    private IQueryable<RefreshToken> Tokens() =>
        banco.RefreshTokens.IgnoreQueryFilters([Filtros.Organizacao]).AsNoTracking();
}
