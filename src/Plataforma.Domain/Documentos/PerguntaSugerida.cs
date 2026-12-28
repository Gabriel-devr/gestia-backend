namespace Plataforma.Domain.Documentos;

/// <summary>Pergunta que o documento responde, mostrada a quem abre o assistente.</summary>
public sealed class PerguntaSugerida
{
    public const int TamanhoPergunta = 300;

    public PerguntaSugerida(
        Documento documento, string pergunta, DateTimeOffset criadoEm, Guid? id = null)
    {
        Id = id ?? Guid.CreateVersion7();
        DocumentoId = documento.Id;
        EquipeId = documento.EquipeId;
        Pergunta = pergunta;
        CriadoEm = criadoEm;
    }

    private PerguntaSugerida()
    {
    }

    public Guid Id { get; private set; }

    public Guid DocumentoId { get; private set; }

    public Documento Documento { get; private set; } = null!;

    public Guid EquipeId { get; private set; }

    public string Pergunta { get; private set; } = "";

    public DateTimeOffset CriadoEm { get; private set; }
}
