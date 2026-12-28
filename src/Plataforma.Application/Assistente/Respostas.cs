using Plataforma.Application.Equipes;
using Plataforma.Application.Fontes;

namespace Plataforma.Application.Assistente;

/// <param name="Resposta">Texto com marcas [1], [2] depois de cada afirmação.</param>
/// <param name="EncontrouEvidencia">Falso quando os documentos não respondem à pergunta.</param>
public sealed record ConsultaDaEquipe(
    Guid Id,
    Guid EquipeId,
    string EquipeNome,
    Pessoa Usuario,
    string Pergunta,
    string Resposta,
    bool EncontrouEvidencia,
    IReadOnlyList<Citacao> Citacoes,
    DateTimeOffset CriadoEm);

public sealed record Citacao : TrechoFonte
{
    public Citacao(TrechoFonte fonte, int ordem) : base(fonte) => Ordem = ordem;

    /// <summary>Número que aparece no texto da resposta.</summary>
    public int Ordem { get; }
}
