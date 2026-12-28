namespace Plataforma.Domain.Documentos;

public enum TipoDocumento
{
    Norma,
    Procedimento,
    Manual,
    Ata,
    Planilha,
    Outro,
}

public enum StatusDocumento
{
    Vigente,

    /// <summary>Uma versão nova tomou o lugar. Não tem volta.</summary>
    Substituido,
    Revogado,
}

public enum StatusIndexacao
{
    Pendente,
    Processando,
    Indexado,
    Erro,
}
