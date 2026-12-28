using Plataforma.Domain.Documentos;

namespace Plataforma.Infrastructure.Indexacao;

/// <summary>Lê um formato. Roda em uma thread própria e pode ser interrompido pelo coletor.</summary>
public interface ILeitorDeArquivo
{
    FormatoDeArquivo Formato { get; }

    /// <param name="arquivo">Aceita mudança de posição. Quem chama o fecha.</param>
    void Ler(Stream arquivo, ColetorDeParagrafos coletor);
}
