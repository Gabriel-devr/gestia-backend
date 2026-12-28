using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Comum;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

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

    public static readonly Falha NomeDeEquipe =
        new(TipoFalha.Conflito, "Já existe uma equipe com este nome.");

    public static readonly Falha Membro =
        new(TipoFalha.Conflito, "Esta pessoa já faz parte da equipe.");

    public static readonly Falha Arquivo = new(
        TipoFalha.Conflito, "Este arquivo já foi enviado para a equipe.", "documento_duplicado");

    public static readonly Falha Substituicao =
        new(TipoFalha.Conflito, "Só um documento vigente pode ser substituído.");

    private static readonly Dictionary<string, Falha> PorIndice = new()
    {
        ["IX_Organizacao_Cnpj"] = Cnpj,
        ["IX_Usuario_EmailNormalizado"] = Email,
        ["IX_Equipe_OrganizacaoId_NomeNormalizado"] = NomeDeEquipe,
        ["PK_MembroEquipe"] = Membro,
        ["IX_Documento_EquipeId_HashSha256"] = Arquivo,
        ["IX_Documento_SubstituiDocumentoId"] = Substituicao,
    };

    /// <summary>Olha todas as empresas: o e-mail é único na plataforma inteira.</summary>
    public static Task<bool> EmailEmUsoAsync(
        this IBanco banco, string? email, CancellationToken cancelamento)
    {
        var normalizado = Usuario.NormalizarEmail(email);
        return banco.Usuarios.IgnoreQueryFilters([Filtros.Organizacao])
            .AnyAsync(u => u.EmailNormalizado == normalizado, cancelamento);
    }

    /// <summary>Olha só a empresa do escopo.</summary>
    /// <param name="exceto">A própria equipe, quando ela já existe.</param>
    public static Task<bool> NomeDeEquipeEmUsoAsync(
        this IBanco banco, string? nome, Guid? exceto, CancellationToken cancelamento)
    {
        var normalizado = Equipe.NormalizarNome(nome);
        return banco.Equipes.AnyAsync(
            e => e.NomeNormalizado == normalizado && e.Id != exceto, cancelamento);
    }

    /// <summary>
    /// Olha só a equipe. Arquivo que falhou na indexação ou foi substituído não conta, com a mesma
    /// regra do índice.
    /// </summary>
    public static Task<bool> ArquivoEmUsoAsync(
        this IBanco banco, Guid equipeId, string hashSha256, CancellationToken cancelamento) =>
        banco.Documentos.AnyAsync(
            d => d.EquipeId == equipeId
                && d.HashSha256 == hashSha256
                && d.Status != StatusDocumento.Substituido
                && d.StatusIndexacao != StatusIndexacao.Erro,
            cancelamento);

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
