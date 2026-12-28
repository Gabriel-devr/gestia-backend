using System.Collections.Immutable;
using Microsoft.Extensions.Caching.Memory;
using Plataforma.Application.Comum;

namespace Plataforma.Application.Acesso;

/// <summary>
/// Pessoas, empresas e sessões que passaram pela conferência há menos de um minuto. Quem desativa,
/// suspende ou encerra chama <see cref="Esquecer"/> depois de gravar, e o efeito é imediato.
/// </summary>
/// <remarks>Só guarda quem passou: um acesso devolvido também vale na hora.</remarks>
public sealed class CacheDeSessoes(IRelogio relogio) : IDisposable
{
    public static readonly TimeSpan Validade = TimeSpan.FromMinutes(1);

    private readonly MemoryCache _entradas = new(new MemoryCacheOptions());
    private readonly Lock _trava = new();
    private long _versao;

    /// <summary>Leia antes de consultar o banco e devolva em <see cref="Guardar"/>.</summary>
    public long Versao
    {
        get
        {
            lock (_trava)
            {
                return _versao;
            }
        }
    }

    public bool Contem(Guid id) =>
        _entradas.TryGetValue(id, out DateTimeOffset ate) && relogio.Agora < ate;

    /// <summary>
    /// Não guarda nada se alguém chamou <see cref="Esquecer"/> desde a versão informada: o que foi lido
    /// do banco pode ser de antes da mudança.
    /// </summary>
    public void Guardar(long versao, ImmutableArray<Guid> ids)
    {
        lock (_trava)
        {
            if (versao != _versao)
            {
                return;
            }

            var ate = relogio.Agora + Validade;
            foreach (var id in ids)
            {
                _entradas.Set(id, ate, Validade);
            }
        }
    }

    /// <param name="ids">Da pessoa, da empresa ou das sessões que mudaram.</param>
    public void Esquecer(params ReadOnlySpan<Guid> ids)
    {
        lock (_trava)
        {
            _versao++;
            foreach (var id in ids)
            {
                _entradas.Remove(id);
            }
        }
    }

    public void Dispose() => _entradas.Dispose();
}
