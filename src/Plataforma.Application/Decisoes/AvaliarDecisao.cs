using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Decisoes;

namespace Plataforma.Application.Decisoes;

/// <summary>Aprova ou rejeita a decisão, uma vez só e nunca por quem a propôs.</summary>
public sealed class AvaliarDecisao(
    IBanco banco,
    IUsuarioAtual atual,
    ConsultarDecisoes consultar,
    IRelogio relogio,
    IValidator<AprovarDecisao> validadorDeAprovacao,
    IValidator<RejeitarDecisao> validadorDeRejeicao)
{
    public Task<Result<DecisaoDaEquipe>> AprovarAsync(
        Guid decisaoId, AprovarDecisao dados, CancellationToken cancelamento) =>
        AvaliarAsync(
            decisaoId,
            () => validadorDeAprovacao.Conferir(dados),
            (decisao, avaliador) => decisao.Aprovar(avaliador, dados.Comentario, relogio.Agora),
            cancelamento);

    public Task<Result<DecisaoDaEquipe>> RejeitarAsync(
        Guid decisaoId, RejeitarDecisao dados, CancellationToken cancelamento) =>
        AvaliarAsync(
            decisaoId,
            () => validadorDeRejeicao.Conferir(dados),
            (decisao, avaliador) => decisao.Rejeitar(avaliador, dados.Comentario!, relogio.Agora),
            cancelamento);

    private async Task<Result<DecisaoDaEquipe>> AvaliarAsync(
        Guid decisaoId,
        Func<Falha?> conferir,
        Action<Decisao, Guid> avaliar,
        CancellationToken cancelamento)
    {
        if (await consultar.AcharAsync(decisaoId, cancelamento) is not { } decisao)
        {
            return FalhasDeDecisao.NaoExiste;
        }

        var avaliador = atual.Id!.Value;
        if (decisao.PropostaPorId == avaliador)
        {
            return FalhasDeDecisao.ProponenteNaoAvalia;
        }

        if (decisao.Status != StatusDecisao.AguardandoAprovacao)
        {
            return FalhasDeDecisao.JaAvaliada;
        }

        if (conferir() is { } invalida)
        {
            return invalida;
        }

        avaliar(decisao, avaliador);
        try
        {
            await banco.SaveChangesAsync(cancelamento);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Outra avaliação foi gravada depois da leitura acima.
            return FalhasDeDecisao.JaAvaliada;
        }

        return await consultar.ObterAsync(decisaoId, cancelamento);
    }
}
