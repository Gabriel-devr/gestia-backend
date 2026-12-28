using Plataforma.Domain.Organizacoes;

namespace Plataforma.Domain.Equipes;

public sealed class Equipe
{
    public const int TamanhoNome = 120;
    public const int TamanhoDescricao = 500;

    public Equipe(
        Guid organizacaoId,
        string nome,
        string? descricao,
        DateTimeOffset criadoEm,
        Guid? id = null)
    {
        Id = id ?? Guid.CreateVersion7();
        OrganizacaoId = organizacaoId;
        Ativa = true;
        CriadoEm = criadoEm;
        Editar(nome, descricao);
    }

    private Equipe()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrganizacaoId { get; private set; }

    public Organizacao Organizacao { get; private set; } = null!;

    public string Nome { get; private set; } = "";

    /// <summary>Gerado pelo banco. Compare com <see cref="NormalizarNome"/>.</summary>
    public string NomeNormalizado { get; private set; } = "";

    /// <summary>Vazia quando não informada, nunca nula.</summary>
    public string Descricao { get; private set; } = "";

    public bool Ativa { get; private set; }

    public DateTimeOffset CriadoEm { get; private set; }

    public static string NormalizarNome(string? nome) => (nome ?? "").Trim().ToLowerInvariant();

    public void Editar(string nome, string? descricao)
    {
        Nome = nome.Trim();
        Descricao = descricao?.Trim() ?? "";
    }
}
