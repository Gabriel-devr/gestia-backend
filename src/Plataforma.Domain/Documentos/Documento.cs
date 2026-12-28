using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Domain.Documentos;

public sealed class Documento
{
    public const int TamanhoTitulo = 200;
    public const int TamanhoNomeArquivo = 255;
    public const int TamanhoErro = 500;
    public const int TamanhoMaximoBytes = 20 * 1024 * 1024;

    /// <summary>Nasce vigente e já na fila de indexação.</summary>
    public Documento(
        Equipe equipe,
        string titulo,
        TipoDocumento tipo,
        ArquivoEnviado arquivo,
        Guid enviadoPorId,
        DateTimeOffset criadoEm,
        Guid? id = null)
    {
        Id = id ?? Guid.CreateVersion7();
        EquipeId = equipe.Id;
        Titulo = titulo.Trim();
        Tipo = tipo;
        Status = StatusDocumento.Vigente;
        NomeArquivo = arquivo.Nome;
        CaminhoStorage =
            $"org/{equipe.OrganizacaoId}/equipe/{equipe.Id}/{Id}{arquivo.Formato.Extensao}";
        MimeType = arquivo.Formato.MimeType;
        TamanhoBytes = arquivo.TamanhoBytes;
        HashSha256 = arquivo.HashSha256;
        StatusIndexacao = StatusIndexacao.Pendente;
        IndexarAPartirDe = criadoEm;
        EnviadoPorId = enviadoPorId;
        CriadoEm = criadoEm;
    }

    private Documento()
    {
    }

    public Guid Id { get; private set; }

    public Guid EquipeId { get; private set; }

    public Equipe Equipe { get; private set; } = null!;

    public string Titulo { get; private set; } = "";

    public TipoDocumento Tipo { get; private set; }

    public StatusDocumento Status { get; private set; }

    /// <summary>A versão que este documento substituiu.</summary>
    public Guid? SubstituiDocumentoId { get; private set; }

    public string NomeArquivo { get; private set; } = "";

    public string CaminhoStorage { get; private set; } = "";

    public string MimeType { get; private set; } = "";

    public int TamanhoBytes { get; private set; }

    public string HashSha256 { get; private set; } = "";

    /// <summary>Nulo até indexar.</summary>
    public int? TotalPaginas { get; private set; }

    public StatusIndexacao StatusIndexacao { get; private set; }

    /// <summary>Preenchido só em <see cref="StatusIndexacao.Erro"/>.</summary>
    public string? ErroIndexacao { get; private set; }

    /// <summary>
    /// Pendente: a partir de quando pode ser pego. Processando: até quando está reservado. Nulo fora da
    /// fila.
    /// </summary>
    public DateTimeOffset? IndexarAPartirDe { get; private set; }

    public short TentativasIndexacao { get; private set; }

    /// <summary>Desde quando a busca o alcança.</summary>
    public DateTimeOffset? IndexadoEm { get; private set; }

    public Guid EnviadoPorId { get; private set; }

    public Usuario EnviadoPor { get; private set; } = null!;

    public DateTimeOffset CriadoEm { get; private set; }

    /// <summary>Toma o lugar de uma versão vigente da mesma equipe. As duas mudam juntas.</summary>
    public void Substituir(Documento anterior)
    {
        if (anterior.EquipeId != EquipeId || anterior.Status != StatusDocumento.Vigente)
        {
            throw new InvalidOperationException(
                "Só um documento vigente da mesma equipe pode ser substituído.");
        }

        SubstituiDocumentoId = anterior.Id;
        anterior.Status = StatusDocumento.Substituido;
    }

    /// <summary>Tira o documento das respostas. Revogar de novo não muda nada.</summary>
    public void Revogar()
    {
        ExigirNaoSubstituido();
        Status = StatusDocumento.Revogado;
    }

    /// <summary>Volta a valer. Reativar um documento vigente não muda nada.</summary>
    public void Reativar(DateTimeOffset agora)
    {
        ExigirNaoSubstituido();
        if (Status == StatusDocumento.Vigente)
        {
            return;
        }

        Status = StatusDocumento.Vigente;
        if (StatusIndexacao == StatusIndexacao.Indexado)
        {
            // As respostas dadas na ausência dele deixam de servir para a mesma pergunta.
            IndexadoEm = agora;
        }
    }

    public void ConcluirIndexacao(int totalPaginas, DateTimeOffset agora)
    {
        StatusIndexacao = StatusIndexacao.Indexado;
        TotalPaginas = totalPaginas;
        IndexadoEm = agora;
        ErroIndexacao = null;
        IndexarAPartirDe = null;
    }

    public void RecusarIndexacao(string motivo)
    {
        StatusIndexacao = StatusIndexacao.Erro;
        ErroIndexacao = motivo;
        IndexadoEm = null;
        IndexarAPartirDe = null;
    }

    private void ExigirNaoSubstituido()
    {
        if (Status == StatusDocumento.Substituido)
        {
            throw new InvalidOperationException("O documento já foi substituído.");
        }
    }
}
