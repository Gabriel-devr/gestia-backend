using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Acesso;

/// <summary>Abre, continua e encerra sessões. A sessão é a família dos tokens de renovação.</summary>
public sealed class Sessoes(
    IBanco banco,
    IEmissorDeToken emissor,
    CacheDeSessoes cache,
    IRelogio relogio,
    IOptions<OpcoesSessao> opcoes)
{
    /// <summary>Só prepara: quem chama salva.</summary>
    public SessaoAberta Abrir(Usuario usuario) => Continuar(usuario, Guid.NewGuid());

    /// <summary>Cria o próximo par de tokens da sessão. Quem chama salva.</summary>
    public SessaoAberta Continuar(Usuario usuario, Guid sessaoId)
    {
        var token = TokenOpaco.Gerar();
        var agora = relogio.Agora;
        var validade = TimeSpan.FromDays(opcoes.Value.DiasRenovacao);
        banco.RefreshTokens.Add(new RefreshToken(
            usuario.Id, sessaoId, TokenOpaco.Resumir(token), agora, agora + validade));
        return new SessaoAberta(
            new RespostaLogin(emissor.Emitir(usuario, sessaoId), UsuarioLogado.De(usuario)),
            token,
            validade);
    }

    public async Task EncerrarAsync(Guid sessaoId, CancellationToken cancelamento)
    {
        var usuarioId = await SemFiltro()
            .Where(t => t.FamiliaId == sessaoId && t.RevogadoEm == null)
            .Select(t => (Guid?)t.UsuarioId)
            .FirstOrDefaultAsync(cancelamento);
        if (usuarioId is not { } id)
        {
            return;
        }

        // A gravação não é cancelada no fim: se ela valer no banco, o cache precisa saber.
        await using (var transacao = await banco.Database.BeginTransactionAsync(cancelamento))
        {
            await banco.TravarUsuarioAsync(id, TravaDeUsuario.Exclusiva, cancelamento);
            await RevogarAsync(SemFiltro().Where(t => t.FamiliaId == sessaoId), cancelamento);
            await transacao.CommitAsync(CancellationToken.None);
        }

        cache.Esquecer(sessaoId);
    }

    /// <summary>
    /// Aplica uma mudança que derruba a pessoa, como senha nova ou conta desativada, e encerra todas as
    /// sessões dela na mesma transação.
    /// </summary>
    /// <param name="mudar">
    /// Roda com a conta travada e salva o que mudou. Se devolver falso, nada é gravado.
    /// </param>
    /// <returns>O que <paramref name="mudar"/> devolveu.</returns>
    public async Task<bool> EncerrarTodasAsync(
        Guid usuarioId, Func<Task<bool>> mudar, CancellationToken cancelamento)
    {
        List<Guid> encerradas;
        await using (var transacao = await banco.Database.BeginTransactionAsync(cancelamento))
        {
            await banco.TravarUsuarioAsync(usuarioId, TravaDeUsuario.Exclusiva, cancelamento);
            if (!await mudar())
            {
                return false;
            }

            var abertas = SemFiltro().Where(t => t.UsuarioId == usuarioId && t.RevogadoEm == null);
            encerradas = await abertas.Select(t => t.FamiliaId).Distinct().ToListAsync(cancelamento);
            await RevogarAsync(abertas, cancelamento);
            await transacao.CommitAsync(CancellationToken.None);
        }

        cache.Esquecer([usuarioId, .. encerradas]);
        return true;
    }

    private Task<int> RevogarAsync(IQueryable<RefreshToken> tokens, CancellationToken cancelamento)
    {
        var agora = relogio.Agora;
        return tokens.Where(t => t.RevogadoEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevogadoEm, agora), cancelamento);
    }

    private IQueryable<RefreshToken> SemFiltro() =>
        banco.RefreshTokens.IgnoreQueryFilters([Filtros.Organizacao]);
}
