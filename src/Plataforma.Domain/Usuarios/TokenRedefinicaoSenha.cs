namespace Plataforma.Domain.Usuarios;

/// <summary>Pedido de senha nova. O token em si só existe no link enviado à pessoa.</summary>
public sealed class TokenRedefinicaoSenha
{
    public static readonly TimeSpan Validade = TimeSpan.FromHours(1);

    public TokenRedefinicaoSenha(Guid usuarioId, string tokenHash, DateTimeOffset criadoEm)
    {
        Id = Guid.CreateVersion7();
        UsuarioId = usuarioId;
        TokenHash = tokenHash;
        CriadoEm = criadoEm;
        ExpiraEm = criadoEm + Validade;
    }

    private TokenRedefinicaoSenha()
    {
    }

    public Guid Id { get; private set; }

    public Guid UsuarioId { get; private set; }

    public Usuario Usuario { get; private set; } = null!;

    /// <summary>SHA-256 do token, em hexadecimal.</summary>
    public string TokenHash { get; private set; } = "";

    public DateTimeOffset ExpiraEm { get; private set; }

    /// <summary>Preenchido no uso, ou quando a senha muda por outro caminho.</summary>
    public DateTimeOffset? UsadoEm { get; private set; }

    public DateTimeOffset CriadoEm { get; private set; }
}
