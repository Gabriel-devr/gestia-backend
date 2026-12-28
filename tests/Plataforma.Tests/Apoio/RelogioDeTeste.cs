namespace Plataforma.Tests.Apoio;

/// <summary>A hora de verdade, com o avanço que o teste pedir.</summary>
public sealed class RelogioDeTeste : TimeProvider
{
    private TimeSpan _avanco;

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _avanco;

    public void Adiantar(TimeSpan tempo) => _avanco += tempo;
}
