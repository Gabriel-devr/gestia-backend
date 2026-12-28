namespace Plataforma.Application.Comum;

/// <summary>Única fonte de "agora", "hoje" e "no mês". O dia é o do fuso configurado.</summary>
public interface IRelogio
{
    /// <summary>Instante atual em UTC.</summary>
    DateTimeOffset Agora { get; }

    DateOnly Hoje { get; }

    /// <summary>Do dia 1º do mês atual até o dia 1º do mês seguinte.</summary>
    Intervalo MesAtual { get; }

    /// <summary>Instantes que cobrem os dias informados, incluindo o último inteiro.</summary>
    Intervalo Periodo(DateOnly inicio, DateOnly fim);
}

/// <summary>Intervalo em UTC. O início faz parte dele e o fim não.</summary>
public readonly record struct Intervalo(DateTimeOffset Inicio, DateTimeOffset Fim);
