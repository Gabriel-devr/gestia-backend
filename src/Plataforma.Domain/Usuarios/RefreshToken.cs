namespace Plataforma.Domain.Usuarios;

public enum SituacaoRefreshToken
{
    /// <summary>Pode ser trocado por outro.</summary>
    Aberto,

    /// <summary>Trocado há instantes: duas abas renovaram juntas, e a segunda ainda vale.</summary>
    TrocadoAgora,

    /// <summary>Trocado há mais tempo que a tolerância. Sinal de token copiado.</summary>
    Reusado,

    /// <summary>Revogado ou vencido.</summary>
    Encerrado,
}

/// <summary>Renovação de uma sessão. A cada uso, o token é trocado por outro da mesma família.</summary>
public sealed class RefreshToken
{
    public static readonly TimeSpan ToleranciaDeReuso = TimeSpan.FromSeconds(30);

    public RefreshToken(
        Guid usuarioId,
        Guid familiaId,
        string tokenHash,
        DateTimeOffset criadoEm,
        DateTimeOffset expiraEm)
    {
        Id = Guid.CreateVersion7();
        UsuarioId = usuarioId;
        FamiliaId = familiaId;
        TokenHash = tokenHash;
        CriadoEm = criadoEm;
        ExpiraEm = expiraEm;
    }

    private RefreshToken()
    {
    }

    public Guid Id { get; private set; }

    public Guid UsuarioId { get; private set; }

    public Usuario Usuario { get; private set; } = null!;

    /// <summary>Uma por login. Identifica a sessão.</summary>
    public Guid FamiliaId { get; private set; }

    /// <summary>SHA-256 do token, em hexadecimal.</summary>
    public string TokenHash { get; private set; } = "";

    public DateTimeOffset ExpiraEm { get; private set; }

    /// <summary>Quando foi trocado por outro.</summary>
    public DateTimeOffset? UsadoEm { get; private set; }

    /// <summary>Quando a sessão foi encerrada. Não tem tolerância.</summary>
    public DateTimeOffset? RevogadoEm { get; private set; }

    public DateTimeOffset CriadoEm { get; private set; }

    public SituacaoRefreshToken SituacaoEm(DateTimeOffset agora)
    {
        if (RevogadoEm is not null || ExpiraEm <= agora)
        {
            return SituacaoRefreshToken.Encerrado;
        }

        if (UsadoEm is not { } uso)
        {
            return SituacaoRefreshToken.Aberto;
        }

        return agora - uso <= ToleranciaDeReuso
            ? SituacaoRefreshToken.TrocadoAgora
            : SituacaoRefreshToken.Reusado;
    }
}
