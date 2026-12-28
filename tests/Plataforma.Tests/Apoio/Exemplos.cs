using System.Security.Cryptography;
using Plataforma.Domain.Acoes;
using Plataforma.Domain.Decisoes;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Relatorios;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Tests.Apoio;

/// <summary>Entidades válidas, sem repetir o que é único, para os testes de uma classe não colidirem.</summary>
public static class Exemplos
{
    /// <summary>Sem fração de segundo: o banco guarda microssegundos, e o .NET, menos que isso.</summary>
    public static readonly DateTimeOffset Agora = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    public static Organizacao Empresa(string? cnpj = null) =>
        new("Empresa", cnpj ?? RandomNumberGenerator.GetString("0123456789", Cnpj.Tamanho), Agora);

    public static Usuario Pessoa(Organizacao empresa, string? email = null)
    {
        var pessoa = new Usuario(
            empresa.Id, "Pessoa", email ?? EmailNovo(), PapelSistema.Usuario, Agora);
        pessoa.DefinirSenha("hash");
        return pessoa;
    }

    public static Usuario SuperAdmin()
    {
        var pessoa = new Usuario(null, "Super", EmailNovo(), PapelSistema.SuperAdmin, Agora);
        pessoa.DefinirSenha("hash");
        return pessoa;
    }

    public static Equipe Equipe(Organizacao empresa, string nome = "Equipe") =>
        new(empresa.Id, nome, null, Agora);

    /// <summary>Vigente e na fila de indexação.</summary>
    public static Documento Documento(Equipe equipe, Usuario autor, string? hash = null) =>
        new(equipe, "Documento", TipoDocumento.Norma,
            new("documento.pdf", FormatoDeArquivo.Pdf, 1_000, hash ?? HashNovo()), autor.Id, Agora);

    public static BlocoBusca Bloco(Documento documento) =>
        new(documento, 1, 1, "Texto", Vetor(0), 10, Agora);

    /// <summary>Esperando avaliação.</summary>
    public static Decisao Decisao(
        Guid equipeId, Guid propostaPorId, string titulo = "Decisão", DateTimeOffset? em = null,
        params IEnumerable<TrechoDocumento> fontes) =>
        new(equipeId, propostaPorId, titulo, "Contexto", null, "Justificativa",
            fontes.Select(t => new Evidencia(t.Id, t.DocumentoId)), null, em ?? Agora);

    /// <summary>Aberta e avulsa, a não ser que venha de uma decisão.</summary>
    public static Acao Acao(
        Guid equipeId, Guid responsavelId, Guid criadaPorId, string titulo = "Ação", DateOnly? prazo = null,
        Guid? decisaoId = null) =>
        new(equipeId, decisaoId, titulo, null, responsavelId, criadaPorId,
            prazo ?? new DateOnly(2099, 1, 1), Agora);

    /// <summary>De um dia só, o de <see cref="Agora"/>.</summary>
    public static Relatorio Relatorio(
        Guid equipeId, Guid geradoPorId, DateTimeOffset? em = null, params IEnumerable<TrechoDocumento> fontes) =>
        new(equipeId, geradoPorId, new(2026, 12, 22), new(2026, 12, 22), new(1, 2, 3, 4, 5, 6, 7),
            "## Decisões", fontes.Select(t => t.Id), em ?? Agora);

    /// <summary>Aponta para um eixo só. Dois eixos diferentes ficam à distância 1.</summary>
    public static float[] Vetor(int eixo)
    {
        var vetor = new float[BlocoBusca.Dimensoes];
        vetor[eixo] = 1;
        return vetor;
    }

    public static string HashNovo() => RandomNumberGenerator.GetHexString(64, lowercase: true);

    public static string EmailNovo() => $"{Guid.NewGuid():N}@exemplo.com";
}
