using Plataforma.Application.Acoes;
using Plataforma.Application.Decisoes;
using Plataforma.Application.Documentos;

namespace Plataforma.Application.Paineis;

/// <param name="DecisoesPendentes">Da mais antiga para a mais recente.</param>
/// <param name="AcoesAtrasadas">Por prazo.</param>
/// <param name="AcoesEmAndamento">
/// Por prazo. Uma ação atrasada em andamento aparece nas duas listas.
/// </param>
/// <param name="DocumentosComErro">Só os vigentes.</param>
public sealed record PainelEquipe(
    Guid EquipeId,
    string EquipeNome,
    TotaisDaEquipe Totais,
    IReadOnlyList<DecisaoDaEquipe> DecisoesPendentes,
    IReadOnlyList<AcaoDaEquipe> AcoesAtrasadas,
    IReadOnlyList<AcaoDaEquipe> AcoesEmAndamento,
    IReadOnlyList<DocumentoDaEquipe> DocumentosComErro);

public sealed record TotaisDaEquipe(
    int DecisoesPendentes, int AcoesAtrasadas, int AcoesEmAndamento, int DocumentosComErro);

/// <param name="DocumentosComErro">Só os vigentes, do mais recente para o mais antigo.</param>
public sealed record PainelEmpresa(
    TotaisDaEmpresa Totais, IReadOnlyList<DocumentoDaEquipe> DocumentosComErro);

/// <param name="Usuarios">Inclui o Admin e quem está com a conta desativada.</param>
public sealed record TotaisDaEmpresa(
    int Usuarios,
    int Equipes,
    int Documentos,
    int DocumentosNoMes,
    int ConsultasNoMes,
    int DecisoesNoMes);
