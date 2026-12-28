namespace Plataforma.Application.Comum;

public enum TipoFalha
{
    Validacao,
    NaoAutenticado,
    SemPermissao,
    NaoEncontrado,
    Conflito,
    ArmazenamentoIndisponivel,
    AssistenteIndisponivel,
    TempoEsgotado,
}

/// <summary>Recusa prevista pela regra de negócio, com a mensagem que a pessoa vai ler.</summary>
public sealed record Falha(TipoFalha Tipo, string Detalhe, string? Codigo = null)
{
    /// <summary>Mensagens por campo. Nulo quando a recusa não é de campo.</summary>
    public IReadOnlyDictionary<string, string[]>? Erros { get; private init; }

    /// <summary>Junta as falhas de campo. O detalhe repete a primeira, na ordem recebida.</summary>
    public static Falha DeCampos(params IReadOnlyList<(string Campo, string Mensagem)> falhas)
    {
        if (falhas.Count == 0)
        {
            throw new ArgumentException("Informe ao menos uma falha.", nameof(falhas));
        }

        return new Falha(TipoFalha.Validacao, falhas[0].Mensagem)
        {
            Erros = falhas
                .GroupBy(f => f.Campo)
                .ToDictionary(g => g.Key, g => g.Select(f => f.Mensagem).ToArray()),
        };
    }
}
