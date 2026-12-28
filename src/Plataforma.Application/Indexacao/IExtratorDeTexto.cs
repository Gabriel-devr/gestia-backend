using Plataforma.Domain.Documentos;

namespace Plataforma.Application.Indexacao;

/// <summary>Um parágrafo como está no arquivo, já limpo e nunca vazio.</summary>
public sealed class Paragrafo(int pagina, string texto)
{
    public int Pagina { get; } = pagina;

    public string Texto { get; } = texto;

    public bool EhTitulo { get; set; }
}

/// <param name="TotalPaginas">Ao menos 1. No DOCX é uma estimativa.</param>
public sealed record TextoExtraido(IReadOnlyList<Paragrafo> Paragrafos, int TotalPaginas);

public interface IExtratorDeTexto
{
    /// <param name="arquivo">
    /// Passa a ser do extrator, que o fecha. Uma leitura travada pode continuar depois da resposta.
    /// </param>
    /// <exception cref="ArquivoRecusadoException">O arquivo não pode ser indexado.</exception>
    Task<TextoExtraido> ExtrairAsync(
        FormatoDeArquivo formato, Stream arquivo, CancellationToken cancelamento);
}

/// <summary>O arquivo não serve, e tentar de novo daria no mesmo.</summary>
/// <param name="motivo">Aparece para quem enviou.</param>
public sealed class ArquivoRecusadoException(string motivo) : Exception(motivo)
{
    public static ArquivoRecusadoException Ilegivel() =>
        new("Não foi possível extrair o texto do arquivo.");

    public static ArquivoRecusadoException ComSenha() =>
        new("O PDF está protegido por senha. Envie uma versão sem senha.");

    public static ArquivoRecusadoException SemTexto(FormatoDeArquivo formato) =>
        new(formato == FormatoDeArquivo.Pdf
            ? "O arquivo não tem texto para extrair. PDFs digitalizados ainda não são aceitos."
            : "O arquivo não tem texto para extrair.");

    public static ArquivoRecusadoException GrandeDemais() =>
        new("O arquivo é grande demais para ser indexado. Divida-o em partes menores.");

    public static ArquivoRecusadoException Demorado() =>
        new("O arquivo demorou demais para ser lido. Envie uma versão mais simples.");

    public static ArquivoRecusadoException Ausente() =>
        new("O arquivo deste documento não está disponível. Envie o arquivo de novo.");
}
