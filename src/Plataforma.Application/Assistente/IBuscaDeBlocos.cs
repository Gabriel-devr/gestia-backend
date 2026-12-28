namespace Plataforma.Application.Assistente;

/// <param name="Distancia">De cosseno: 0 é o mesmo assunto, 1 é nenhuma relação.</param>
public sealed record BlocoProximo(Guid Id, double Distancia);

public interface IBuscaDeBlocos
{
    /// <summary>
    /// Os blocos mais próximos da pergunta, do mais próximo ao mais distante. Só olha documentos vigentes
    /// e indexados da equipe, na empresa do escopo.
    /// </summary>
    Task<IReadOnlyList<BlocoProximo>> ProcurarAsync(
        Guid equipeId, float[] pergunta, int quantos, CancellationToken cancelamento);
}
