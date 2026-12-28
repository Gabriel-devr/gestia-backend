using Plataforma.Domain.Decisoes;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Domain.Acoes;

/// <summary>Uma tarefa com responsável e prazo, avulsa ou gerada por uma decisão aprovada.</summary>
public sealed class Acao
{
    public const int TamanhoTitulo = 200;
    public const int TamanhoDescricao = 2000;

    /// <param name="decisaoId">Nulo na ação avulsa.</param>
    public Acao(
        Guid equipeId,
        Guid? decisaoId,
        string titulo,
        string? descricao,
        Guid responsavelId,
        Guid criadaPorId,
        DateOnly prazo,
        DateTimeOffset criadoEm,
        Guid? id = null)
    {
        Id = id ?? Guid.CreateVersion7();
        EquipeId = equipeId;
        DecisaoId = decisaoId;
        Titulo = titulo.Trim();
        Descricao = descricao?.Trim() ?? "";
        ResponsavelId = responsavelId;
        CriadaPorId = criadaPorId;
        Prazo = prazo;
        Status = StatusAcao.Aberta;
        CriadoEm = criadoEm;
    }

    private Acao()
    {
    }

    public Guid Id { get; private set; }

    public Guid EquipeId { get; private set; }

    public Equipe Equipe { get; private set; } = null!;

    public Guid? DecisaoId { get; private set; }

    public Decisao? Decisao { get; private set; }

    public string Titulo { get; private set; } = "";

    /// <summary>Vazio quando não informada.</summary>
    public string Descricao { get; private set; } = "";

    public Guid ResponsavelId { get; private set; }

    public Usuario Responsavel { get; private set; } = null!;

    public Guid CriadaPorId { get; private set; }

    public Usuario CriadaPor { get; private set; } = null!;

    /// <summary>O último dia para concluir.</summary>
    public DateOnly Prazo { get; private set; }

    public StatusAcao Status { get; private set; }

    /// <summary>Preenchido só em <see cref="StatusAcao.Concluida"/>.</summary>
    public DateTimeOffset? ConcluidaEm { get; private set; }

    public DateTimeOffset CriadoEm { get; private set; }

    /// <summary>
    /// Qualquer mudança vale, porque a tela permite desfazer. Repetir o status não muda nada, nem a data
    /// de conclusão.
    /// </summary>
    public void MudarStatus(StatusAcao status, DateTimeOffset agora)
    {
        if (status == Status)
        {
            return;
        }

        Status = status;
        ConcluidaEm = status == StatusAcao.Concluida ? agora : null;
    }
}
