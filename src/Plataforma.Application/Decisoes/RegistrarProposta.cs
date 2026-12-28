using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Equipes;
using Plataforma.Application.Validacao;
using Plataforma.Domain.Decisoes;

namespace Plataforma.Application.Decisoes;

/// <summary>A proposta com o que só o banco sabe responder, para todas as falhas saírem juntas.</summary>
internal sealed record PropostaConferida(ProporDecisao Dados, bool FontesDaEquipe, bool OrigemDaEquipe);

/// <summary>Propõe uma decisão à equipe do endereço, com os trechos que a sustentam.</summary>
public sealed class RegistrarProposta(
    IBanco banco,
    EquipeAtual equipeAtual,
    IUsuarioAtual atual,
    ConsultarDecisoes consultar,
    IRelogio relogio)
{
    private static readonly ValidadorDeProposta Validador = new();

    public async Task<Result<DecisaoDaEquipe>> ExecutarAsync(
        ProporDecisao dados, CancellationToken cancelamento)
    {
        var equipeId = equipeAtual.Equipe.Id;
        var fontes = await LerFontesAsync(equipeId, dados.TrechoIds ?? [], cancelamento);
        var origem = Leitura.Id(dados.ConsultaOrigemId);
        var origemServe = dados.ConsultaOrigemId is null
            || (origem is not null && await banco.Consultas.AnyAsync(
                c => c.Id == origem && c.EquipeId == equipeId, cancelamento));
        if (Validador.Conferir(new(dados, fontes is not null, origemServe)) is { } invalida)
        {
            return invalida;
        }

        var decisao = new Decisao(
            equipeId,
            atual.Id!.Value,
            dados.Titulo!,
            dados.Contexto!,
            dados.Alternativas,
            dados.Justificativa!,
            fontes!,
            origem,
            relogio.Agora);
        banco.Decisoes.Add(decisao);
        await banco.SaveChangesAsync(cancelamento);
        return await consultar.ObterAsync(decisao.Id, cancelamento);
    }

    /// <summary>Na ordem enviada. Nulo se algum trecho não existe na equipe.</summary>
    private async Task<List<Evidencia>?> LerFontesAsync(
        Guid equipeId, IReadOnlyList<string?> enviados, CancellationToken cancelamento)
    {
        var ids = enviados.Select(Leitura.Id).OfType<Guid>().ToList();
        if (ids.Count < enviados.Count)
        {
            return null;
        }

        if (ids.Count == 0)
        {
            return [];
        }

        var documentos = await banco.TrechosDocumento
            .Where(t => ids.Contains(t.Id) && t.EquipeId == equipeId)
            .ToDictionaryAsync(t => t.Id, t => t.DocumentoId, cancelamento);
        return ids.TrueForAll(documentos.ContainsKey)
            ? ids.ConvertAll(id => new Evidencia(id, documentos[id]))
            : null;
    }
}
