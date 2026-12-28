using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Plataforma.Application.Comum;
using Plataforma.Application.Indexacao;
using Plataforma.Domain.Documentos;

namespace Plataforma.Infrastructure.Seed;

/// <summary>
/// Vetores dos documentos de demonstração, gerados uma vez e guardados com o código, para o seed não
/// depender do serviço de IA nem gastar a cota dele.
/// </summary>
/// <param name="Modelo">Vetores de modelos diferentes não se comparam.</param>
/// <param name="Vetores">Em base64, pelo resumo do texto. Texto que mudou fica sem vetor.</param>
public sealed record VetoresDoSeed(string Modelo, IReadOnlyDictionary<string, string> Vetores)
{
    /// <summary>Argumento do comando que gera o arquivo.</summary>
    public const string Argumento = "--gerar-vetores";

    private const string Recurso = "Seed.vetores.json";

    private static readonly JsonSerializerOptions Formato =
        new(JsonSerializerDefaults.Web) { WriteIndented = true, NewLine = "\n" };

    /// <summary>Os que vieram com o código. Nulo se ainda não foram gerados.</summary>
    public static VetoresDoSeed? Ler()
    {
        using var arquivo = typeof(VetoresDoSeed).Assembly.GetManifestResourceStream(Recurso);
        return arquivo is null ? null : JsonSerializer.Deserialize<VetoresDoSeed>(arquivo, Formato);
    }

    /// <summary>Um pedido ao serviço de IA por bloco.</summary>
    /// <exception cref="IaException"/>
    public static async Task<VetoresDoSeed> GerarAsync(
        string modelo, IGeradorEmbedding embeddings, IRelogio relogio, CancellationToken cancelamento)
    {
        var vetores = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (documento, bloco) in Semeador.MontarBlocos(relogio))
        {
            var vetor = await embeddings.DoDocumentoAsync(
                documento.Titulo, bloco.Conteudo, cancelamento);
            vetores[Resumir(documento, bloco)] =
                Convert.ToBase64String(MemoryMarshal.AsBytes<float>(vetor));
        }

        return new VetoresDoSeed(modelo, vetores);
    }

    public string Escrever() => JsonSerializer.Serialize(this, Formato) + "\n";

    internal float[]? Procurar(Documento documento, BlocoMontado bloco)
    {
        if (!Vetores.TryGetValue(Resumir(documento, bloco), out var texto))
        {
            return null;
        }

        var vetor = MemoryMarshal.Cast<byte, float>(Convert.FromBase64String(texto)).ToArray();
        return vetor.Length == BlocoBusca.Dimensoes ? vetor : null;
    }

    private static string Resumir(Documento documento, BlocoMontado bloco) => Convert.ToHexStringLower(
        SHA256.HashData(Encoding.UTF8.GetBytes($"{documento.Titulo}\n{bloco.Conteudo}")));
}
