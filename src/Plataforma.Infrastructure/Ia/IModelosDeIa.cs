using Plataforma.Application.Indexacao;

namespace Plataforma.Infrastructure.Ia;

/// <param name="ParaIndexar">Falso para o modelo que escreve as respostas e as perguntas sugeridas.</param>
public sealed record FalhaDeModelo(string Modelo, MotivoDaIa Motivo, bool ParaIndexar);

public interface IModelosDeIa
{
    /// <summary>
    /// Consulta os modelos configurados, sem gastar cota de geração. Devolve os que não responderam bem.
    /// </summary>
    Task<IReadOnlyList<FalhaDeModelo>> ConferirAsync(
        CancellationToken cancelamento);
}
