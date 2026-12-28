using Plataforma.Application.Comum;

namespace Plataforma.Application.Banco;

/// <summary>
/// Recusas por valor repetido. A checagem prévia e o índice único dão a mesma resposta: dois pedidos
/// simultâneos podem passar juntos pela primeira, e aí é o banco que recusa o segundo.
/// </summary>
public static class Repeticoes
{
    public static readonly Falha Cnpj =
        new(TipoFalha.Conflito, "Este CNPJ já tem cadastro.", "cnpj_cadastrado");

    public static readonly Falha Email =
        new(TipoFalha.Conflito, "Este e-mail já está em uso.", "email_cadastrado");

    private static readonly Dictionary<string, Falha> PorIndice = new()
    {
        ["IX_Organizacao_Cnpj"] = Cnpj,
        ["IX_Usuario_EmailNormalizado"] = Email,
    };

    /// <summary>Salva, ou devolve a recusa do índice. Índice sem mensagem continua sendo exceção.</summary>
    public static async Task<Falha?> SalvarOuRecusarAsync(
        this IBanco banco, CancellationToken cancelamento)
    {
        try
        {
            await banco.SaveChangesAsync(cancelamento);
            return null;
        }
        catch (RegistroRepetidoException erro)
            when (erro.Indice is { } indice && PorIndice.ContainsKey(indice))
        {
            return PorIndice[indice];
        }
    }
}
