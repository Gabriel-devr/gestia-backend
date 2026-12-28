namespace Plataforma.Domain.Documentos;

/// <param name="Nome">Como a pessoa o chamou. Nunca vira caminho.</param>
/// <param name="HashSha256">Do conteúdo, em hexadecimal minúsculo.</param>
public sealed record ArquivoEnviado(
    string Nome, FormatoDeArquivo Formato, int TamanhoBytes, string HashSha256);
