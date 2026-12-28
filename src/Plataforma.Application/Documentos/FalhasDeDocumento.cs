using Plataforma.Application.Comum;

namespace Plataforma.Application.Documentos;

public static class FalhasDeDocumento
{
    /// <summary>Também para o envio que passa do limite do servidor e nem chega a ser lido.</summary>
    public const string ArquivoGrande = "O arquivo passa do limite de 20 MB.";

    internal static readonly Falha NaoExiste =
        new(TipoFalha.NaoEncontrado, "Este documento não existe.");

    internal static readonly Falha SemArquivo =
        new(TipoFalha.NaoEncontrado, "O arquivo deste documento não está disponível.");

    internal static readonly Falha JaSubstituido = new(
        TipoFalha.Conflito, "Este documento já foi substituído por uma nova versão.");
}
