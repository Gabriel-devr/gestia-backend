namespace Plataforma.Domain.Auditoria;

public enum AcaoAuditoria
{
    Criou,
    Alterou,
}

/// <summary>Registro de uma mudança. Nunca é alterado nem apagado.</summary>
public sealed class LogAuditoria
{
    public LogAuditoria(
        Guid? organizacaoId,
        Guid? usuarioId,
        AcaoAuditoria acao,
        string entidade,
        Guid entidadeId,
        string dados,
        DateTimeOffset criadoEm)
    {
        Id = Guid.CreateVersion7();
        OrganizacaoId = organizacaoId;
        UsuarioId = usuarioId;
        Acao = acao;
        Entidade = entidade;
        EntidadeId = entidadeId;
        Dados = dados;
        CriadoEm = criadoEm;
    }

    private LogAuditoria()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Empresa afetada, mesmo quando quem age é o SuperAdmin.</summary>
    public Guid? OrganizacaoId { get; private set; }

    /// <summary>Quem fez. Nulo quando não havia ninguém autenticado.</summary>
    public Guid? UsuarioId { get; private set; }

    public AcaoAuditoria Acao { get; private set; }

    public string Entidade { get; private set; } = "";

    /// <summary>Em um vínculo, é a equipe, e a pessoa vai em <see cref="Dados"/>.</summary>
    public Guid EntidadeId { get; private set; }

    /// <summary>JSON só com os campos liberados para auditoria.</summary>
    public string Dados { get; private set; } = "{}";

    public DateTimeOffset CriadoEm { get; private set; }
}
