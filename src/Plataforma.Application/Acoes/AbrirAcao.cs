using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Equipes;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Acoes;
using Plataforma.Domain.Decisoes;

namespace Plataforma.Application.Acoes;

/// <summary>A ação com o que só o banco e o relógio sabem, para todas as falhas saírem juntas.</summary>
internal sealed record AcaoConferida(
    CriarAcao Dados, bool ResponsavelNaEquipe, DateOnly? Prazo, DateOnly Hoje, bool DecisaoServe);

/// <summary>Cria uma ação para alguém da equipe, avulsa ou de uma decisão aprovada.</summary>
public sealed class AbrirAcao(
    IBanco banco,
    EquipeAtual equipeAtual,
    IUsuarioAtual atual,
    ConsultarAcoes consultar,
    IRelogio relogio)
{
    private static readonly ValidadorDeAcao Validador = new();

    public async Task<Result<AcaoDaEquipe>> ExecutarAsync(
        CriarAcao dados, CancellationToken cancelamento)
    {
        var equipeId = equipeAtual.Equipe.Id;
        var responsavelId = Leitura.Id(dados.ResponsavelId);
        var decisaoId = Leitura.Id(dados.DecisaoId);
        var prazo = Leitura.Dia(dados.Prazo);
        var conferida = new AcaoConferida(
            dados,
            responsavelId is not null && await banco.VinculosAbertos().AnyAsync(
                m => m.EquipeId == equipeId && m.UsuarioId == responsavelId && m.Usuario.Ativo,
                cancelamento),
            prazo,
            relogio.Hoje,
            dados.DecisaoId is null
                || (decisaoId is not null && await banco.Decisoes.AnyAsync(
                    d => d.Id == decisaoId
                        && d.EquipeId == equipeId
                        && d.Status == StatusDecisao.Aprovada,
                    cancelamento)));
        if (Validador.Conferir(conferida) is { } invalida)
        {
            return invalida;
        }

        var acao = new Acao(
            equipeId,
            decisaoId,
            dados.Titulo!,
            dados.Descricao,
            responsavelId!.Value,
            atual.Id!.Value,
            prazo!.Value,
            relogio.Agora);
        banco.Acoes.Add(acao);
        await banco.SaveChangesAsync(cancelamento);
        return await consultar.ObterAsync(acao.Id, cancelamento);
    }
}
