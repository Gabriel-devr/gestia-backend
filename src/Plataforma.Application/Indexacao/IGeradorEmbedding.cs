namespace Plataforma.Application.Indexacao;

/// <summary>Transforma texto no vetor que a busca por significado compara.</summary>
/// <remarks>Falha do serviço chega como <see cref="IaException"/>.</remarks>
public interface IGeradorEmbedding
{
    /// <summary>
    /// Vetor de uma parte de documento, com norma 1 e <see cref="Domain.Documentos.BlocoBusca.Dimensoes"/>
    /// posições. Texto além do limite do modelo seria cortado sem aviso: quem chama cuida do tamanho.
    /// </summary>
    Task<float[]> DoDocumentoAsync(string titulo, string texto, CancellationToken cancelamento);

    /// <summary>Vetor de uma pergunta, comparável com o das partes de documento que a respondem.</summary>
    Task<float[]> DaPerguntaAsync(string pergunta, CancellationToken cancelamento);
}
