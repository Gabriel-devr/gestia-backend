using Plataforma.Application.Comum;

namespace Plataforma.Application.Documentos;

/// <summary>Onde ficam os arquivos dos documentos. Ninguém os alcança sem um link temporário.</summary>
/// <remarks>Falha do serviço chega como <see cref="ArmazenamentoException"/>.</remarks>
public interface IArmazenamento
{
    Task EnviarAsync(
        string caminho, string mimeType, Stream conteudo, CancellationToken cancelamento);

    /// <summary>Link que abre o arquivo sem outra credencial. Nulo se o arquivo não existe.</summary>
    /// <param name="baixarComo">
    /// Nome para o navegador salvar o arquivo. Nulo para abri-lo no próprio navegador.
    /// </param>
    Task<Uri?> CriarLinkAsync(
        string caminho, TimeSpan validade, string? baixarComo, CancellationToken cancelamento);

    /// <summary>Copia o arquivo para o destino, em partes. O que passar do tamanho não é copiado.</summary>
    Task<Download> BaixarAsync(
        string caminho, Stream destino, long tamanhoMaximo, CancellationToken cancelamento);

    /// <summary>Falso se não havia o que apagar, o que não é erro.</summary>
    Task<bool> ApagarAsync(string caminho, CancellationToken cancelamento);
}

public enum Download
{
    Completo,
    NaoExiste,

    /// <summary>Passou do tamanho. O destino pode ter ficado com uma parte.</summary>
    GrandeDemais,
}

/// <summary>O serviço de arquivos falhou ou não respondeu a tempo. Nunca leva a resposta dele.</summary>
public sealed class ArmazenamentoException(bool demorou)
    : Exception(demorou ? "O armazenamento não respondeu a tempo." : "O armazenamento falhou.")
{
    /// <summary>Sem resposta no prazo, o que foi pedido ainda pode acontecer.</summary>
    public bool Demorou { get; } = demorou;

    public Falha Falha { get; } = demorou
        ? new(
            TipoFalha.TempoEsgotado,
            "O armazenamento de arquivos demorou demais para responder. Tente de novo em instantes.")
        : new(
            TipoFalha.ArmazenamentoIndisponivel,
            "O armazenamento de arquivos está indisponível. Tente de novo em instantes.");
}
