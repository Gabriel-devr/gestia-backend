using Plataforma.Domain.Consultas;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Domain.Decisoes;

/// <summary>Uma proposta da equipe, avaliada uma vez só, por outra pessoa.</summary>
public sealed class Decisao
{
    public const int TamanhoTitulo = 200;
    public const int TamanhoTexto = 5000;
    public const int TamanhoComentario = 2000;

    private readonly List<FonteDecisao> _fontes = [];

    /// <param name="fontes">Na ordem em que foram escolhidas. As repetidas contam uma vez.</param>
    public Decisao(
        Guid equipeId,
        Guid propostaPorId,
        string titulo,
        string contexto,
        string? alternativas,
        string justificativa,
        IEnumerable<Evidencia> fontes,
        Guid? consultaOrigemId,
        DateTimeOffset criadoEm,
        Guid? id = null)
    {
        Id = id ?? Guid.CreateVersion7();
        EquipeId = equipeId;
        PropostaPorId = propostaPorId;
        Titulo = titulo.Trim();
        Contexto = contexto.Trim();
        Alternativas = alternativas?.Trim() ?? "";
        Justificativa = justificativa.Trim();
        Status = StatusDecisao.AguardandoAprovacao;
        ConsultaOrigemId = consultaOrigemId;
        CriadoEm = criadoEm;
        _fontes.AddRange(fontes.Distinct().Select((f, i) => new FonteDecisao(this, f, i + 1)));
    }

    private Decisao()
    {
    }

    public Guid Id { get; private set; }

    public Guid EquipeId { get; private set; }

    public Equipe Equipe { get; private set; } = null!;

    public string Titulo { get; private set; } = "";

    public string Contexto { get; private set; } = "";

    /// <summary>Vazio quando não informado.</summary>
    public string Alternativas { get; private set; } = "";

    public string Justificativa { get; private set; } = "";

    public StatusDecisao Status { get; private set; }

    public Guid PropostaPorId { get; private set; }

    public Usuario PropostaPor { get; private set; } = null!;

    /// <summary>Nulo enquanto ninguém avaliou, como a data.</summary>
    public Guid? AvaliadaPorId { get; private set; }

    public Usuario? AvaliadaPor { get; private set; }

    public DateTimeOffset? AvaliadaEm { get; private set; }

    public string? ComentarioAvaliacao { get; private set; }

    /// <summary>A pergunta ao assistente que deu origem à proposta, se houver.</summary>
    public Guid? ConsultaOrigemId { get; private set; }

    public Consulta? ConsultaOrigem { get; private set; }

    public IReadOnlyList<FonteDecisao> Fontes => _fontes;

    public DateTimeOffset CriadoEm { get; private set; }

    /// <param name="comentario">Opcional. Só espaços conta como nenhum.</param>
    public void Aprovar(Guid avaliadorId, string? comentario, DateTimeOffset agora) =>
        Avaliar(StatusDecisao.Aprovada, avaliadorId, comentario, agora);

    public void Rejeitar(Guid avaliadorId, string comentario, DateTimeOffset agora)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(comentario);
        Avaliar(StatusDecisao.Rejeitada, avaliadorId, comentario, agora);
    }

    private void Avaliar(
        StatusDecisao status, Guid avaliadorId, string? comentario, DateTimeOffset agora)
    {
        if (avaliadorId == PropostaPorId)
        {
            throw new InvalidOperationException("Quem propôs a decisão não pode avaliá-la.");
        }

        if (Status != StatusDecisao.AguardandoAprovacao)
        {
            throw new InvalidOperationException("A decisão já foi avaliada.");
        }

        Status = status;
        AvaliadaPorId = avaliadorId;
        AvaliadaEm = agora;
        ComentarioAvaliacao = string.IsNullOrWhiteSpace(comentario) ? null : comentario.Trim();
    }
}
