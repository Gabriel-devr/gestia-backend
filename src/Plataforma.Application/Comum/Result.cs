namespace Plataforma.Application.Comum;

/// <summary>Desfecho de um caso de uso que não devolve nada.</summary>
public class Result
{
    public static readonly Result Ok = new(null);

    protected Result(Falha? falha) => Falha = falha;

    /// <summary>Nula quando deu certo.</summary>
    public Falha? Falha { get; }

    public static implicit operator Result(Falha falha) => new(falha);
}

/// <summary>Desfecho de um caso de uso: o valor ou a falha.</summary>
public sealed class Result<T> : Result
{
    private readonly T? _valor;

    private Result(T valor) : base(null) => _valor = valor;

    private Result(Falha falha) : base(falha)
    {
    }

    public T Valor => Falha is null
        ? _valor!
        : throw new InvalidOperationException("Um resultado com falha não tem valor.");

    public static implicit operator Result<T>(T valor) => new(valor);

    public static implicit operator Result<T>(Falha falha) => new(falha);
}
