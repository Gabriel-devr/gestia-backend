using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Domain.Consultas;

/// <summary>Uma pergunta ao assistente e a resposta que ela teve. Não muda depois de gravada.</summary>
public sealed class Consulta
{
    public const int TamanhoPergunta = 2000;

    private readonly List<CitacaoConsulta> _citacoes = [];

    /// <param name="trechoIds">
    /// Os citados, na ordem dos números da resposta. Vazio quando os documentos não respondem.
    /// </param>
    /// <param name="criadoEm">
    /// Quando o pedido chegou, e não quando a resposta ficou pronta: um documento que entrou no meio não
    /// foi levado em conta.
    /// </param>
    public Consulta(
        Guid equipeId,
        Guid usuarioId,
        string pergunta,
        string resposta,
        IEnumerable<Guid> trechoIds,
        DateTimeOffset criadoEm,
        Guid? id = null)
    {
        Id = id ?? Guid.CreateVersion7();
        EquipeId = equipeId;
        UsuarioId = usuarioId;
        Pergunta = pergunta.Trim();
        Resposta = resposta;
        CriadoEm = criadoEm;
        _citacoes.AddRange(trechoIds.Select((t, i) => new CitacaoConsulta(this, t, i + 1)));
        EncontrouEvidencia = _citacoes.Count > 0;
    }

    private Consulta()
    {
    }

    public Guid Id { get; private set; }

    public Guid EquipeId { get; private set; }

    public Equipe Equipe { get; private set; } = null!;

    public Guid UsuarioId { get; private set; }

    public Usuario Usuario { get; private set; } = null!;

    public string Pergunta { get; private set; } = "";

    /// <summary>Texto com as marcas <c>[1]</c>, <c>[2]</c> depois do que cada fonte sustenta.</summary>
    public string Resposta { get; private set; } = "";

    public bool EncontrouEvidencia { get; private set; }

    public IReadOnlyList<CitacaoConsulta> Citacoes => _citacoes;

    public DateTimeOffset CriadoEm { get; private set; }
}
