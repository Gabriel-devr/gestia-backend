using Plataforma.Domain.Organizacoes;

namespace Plataforma.Domain.Usuarios;

public sealed class Usuario
{
    public const int TamanhoNome = 200;
    public const int TamanhoEmail = 254;

    public Usuario(
        Guid? organizacaoId,
        string nome,
        string email,
        PapelSistema papelSistema,
        DateTimeOffset criadoEm,
        Guid? id = null)
    {
        if ((papelSistema == PapelSistema.SuperAdmin) != (organizacaoId is null))
        {
            throw new ArgumentException(
                "Só o SuperAdmin fica sem empresa.", nameof(organizacaoId));
        }

        Id = id ?? Guid.CreateVersion7();
        OrganizacaoId = organizacaoId;
        Nome = nome.Trim();
        Email = email.Trim();
        PapelSistema = papelSistema;
        Ativo = true;
        CriadoEm = criadoEm;
    }

    private Usuario()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Nulo só no SuperAdmin.</summary>
    public Guid? OrganizacaoId { get; private set; }

    public Organizacao? Organizacao { get; private set; }

    public string Nome { get; private set; } = "";

    /// <summary>Como a pessoa digitou.</summary>
    public string Email { get; private set; } = "";

    /// <summary>Gerado pelo banco. Compare com <see cref="NormalizarEmail"/>.</summary>
    public string EmailNormalizado { get; private set; } = "";

    public string SenhaHash { get; private set; } = "";

    public PapelSistema PapelSistema { get; private set; }

    public bool Ativo { get; private set; }

    public DateTimeOffset CriadoEm { get; private set; }

    public static string NormalizarEmail(string? email) =>
        (email ?? "").Trim().ToLowerInvariant();

    public void DefinirSenha(string senhaHash) => SenhaHash = senhaHash;

    public void Ativar() => Ativo = true;

    public void Desativar() => Ativo = false;
}
