namespace Plataforma.Domain.Documentos;

/// <summary>Um parágrafo do documento, que é o que uma resposta pode citar.</summary>
public sealed class TrechoDocumento
{
    public const int TamanhoSecao = 200;

    public TrechoDocumento(
        Documento documento,
        int ordem,
        int pagina,
        string? secao,
        string conteudo,
        bool ehTitulo,
        DateTimeOffset criadoEm,
        Guid? id = null)
    {
        Id = id ?? Guid.CreateVersion7();
        DocumentoId = documento.Id;
        EquipeId = documento.EquipeId;
        Ordem = ordem;
        Pagina = pagina;
        Secao = secao;
        Conteudo = conteudo;
        EhTitulo = ehTitulo;
        CriadoEm = criadoEm;
    }

    private TrechoDocumento()
    {
    }

    public Guid Id { get; private set; }

    public Guid DocumentoId { get; private set; }

    public Documento Documento { get; private set; } = null!;

    public Guid EquipeId { get; private set; }

    /// <summary>Posição no documento.</summary>
    public int Ordem { get; private set; }

    public int Pagina { get; private set; }

    /// <summary>Texto pronto para a tela, como "seção 4.3".</summary>
    public string? Secao { get; private set; }

    public string Conteudo { get; private set; } = "";

    public bool EhTitulo { get; private set; }

    public DateTimeOffset CriadoEm { get; private set; }
}
