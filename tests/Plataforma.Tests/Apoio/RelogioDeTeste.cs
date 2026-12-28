using System.Collections.Concurrent;

namespace Plataforma.Tests.Apoio;

/// <summary>A hora de verdade, com o avanço que o teste pedir. As esperas acabam na hora.</summary>
public sealed class RelogioDeTeste : TimeProvider
{
    private TimeSpan _avanco;

    /// <summary>Quanto o código pediu para esperar, a cada vez.</summary>
    public ConcurrentQueue<TimeSpan> Esperas { get; } = new();

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _avanco;

    public void Adiantar(TimeSpan tempo) => _avanco += tempo;

    public override ITimer CreateTimer(
        TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        if (dueTime <= TimeSpan.Zero || period > TimeSpan.Zero)
        {
            return base.CreateTimer(callback, state, dueTime, period);
        }

        Esperas.Enqueue(dueTime);
        return base.CreateTimer(callback, state, TimeSpan.Zero, period);
    }
}
