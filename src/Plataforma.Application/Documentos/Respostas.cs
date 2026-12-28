using Plataforma.Application.Equipes;
using Plataforma.Domain.Documentos;

namespace Plataforma.Application.Documentos;

/// <param name="ErroIndexacao">Preenchido só quando a indexação falhou.</param>
/// <param name="SubstituiDocumentoId">A versão que este documento substituiu, se houver.</param>
public sealed record DocumentoDaEquipe(
    Guid Id,
    Guid EquipeId,
    string EquipeNome,
    string Titulo,
    TipoDocumento Tipo,
    StatusDocumento Status,
    StatusIndexacao StatusIndexacao,
    string? ErroIndexacao,
    Guid? SubstituiDocumentoId,
    string NomeArquivo,
    string MimeType,
    int TamanhoBytes,
    Pessoa EnviadoPor,
    DateTimeOffset CriadoEm);

public sealed record ArquivoDocumento(Uri Url);
