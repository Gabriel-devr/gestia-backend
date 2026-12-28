namespace Plataforma.Domain.Documentos;

/// <summary>Formatos aceitos no envio.</summary>
public sealed record FormatoDeArquivo
{
    public static readonly FormatoDeArquivo Pdf = new("application/pdf", ".pdf");

    public static readonly FormatoDeArquivo Docx = new(
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document", ".docx");

    private FormatoDeArquivo(string mimeType, string extensao)
    {
        MimeType = mimeType;
        Extensao = extensao;
    }

    public string MimeType { get; }

    /// <summary>Com o ponto.</summary>
    public string Extensao { get; }

    /// <summary>Nulo se o tipo não é aceito.</summary>
    public static FormatoDeArquivo? De(string? mimeType) =>
        mimeType == Pdf.MimeType ? Pdf : mimeType == Docx.MimeType ? Docx : null;
}
