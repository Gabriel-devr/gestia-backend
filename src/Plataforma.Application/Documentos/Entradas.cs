namespace Plataforma.Application.Documentos;

/// <param name="Nome">Como a pessoa o chamou.</param>
/// <param name="MimeType">O que quem enviou diz que é. O conteúdo ainda precisa confirmar.</param>
/// <param name="Abrir">Uma leitura nova, desde o começo, a cada chamada.</param>
public sealed record ArquivoRecebido(
    string Nome, string? MimeType, long TamanhoBytes, Func<Stream> Abrir);

public sealed record EnvioDeDocumento(ArquivoRecebido? Arquivo, string? Titulo, string? Tipo);

public sealed record MudarStatusDoDocumento(string? Status);

/// <summary>Só o envio de uma nova versão leva a "Substituido", por isso ele não está aqui.</summary>
public enum StatusEditavel
{
    Vigente,
    Revogado,
}
