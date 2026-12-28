namespace Plataforma.Domain.Documentos;

/// <summary>Trechos seguidos, reunidos em um texto que a busca por significado compara.</summary>
public sealed class BlocoBusca
{
    /// <summary>Tamanho do vetor. Vetores de modelos diferentes não se comparam.</summary>
    public const int Dimensoes = 768;

    public BlocoBusca(
        Documento documento,
        int ordemInicial,
        int ordemFinal,
        string conteudo,
        float[] embedding,
        int tokens,
        DateTimeOffset criadoEm)
    {
        Id = Guid.CreateVersion7();
        DocumentoId = documento.Id;
        EquipeId = documento.EquipeId;
        OrdemInicial = ordemInicial;
        OrdemFinal = ordemFinal;
        Conteudo = conteudo;
        Embedding = embedding;
        Tokens = tokens;
        CriadoEm = criadoEm;
    }

    private BlocoBusca()
    {
    }

    public Guid Id { get; private set; }

    public Guid DocumentoId { get; private set; }

    public Documento Documento { get; private set; } = null!;

    public Guid EquipeId { get; private set; }

    /// <summary>Ordem do primeiro trecho do bloco.</summary>
    public int OrdemInicial { get; private set; }

    /// <summary>Ordem do último trecho, que também faz parte.</summary>
    public int OrdemFinal { get; private set; }

    public string Conteudo { get; private set; } = "";

    public float[] Embedding { get; private set; } = [];

    public int Tokens { get; private set; }

    public DateTimeOffset CriadoEm { get; private set; }
}
