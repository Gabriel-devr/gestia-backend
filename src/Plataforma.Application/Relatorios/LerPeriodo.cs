using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Equipes;
using Plataforma.Domain.Acoes;
using Plataforma.Domain.Decisoes;
using Plataforma.Domain.Documentos;

namespace Plataforma.Application.Relatorios;

/// <summary>
/// Lê o que a equipe do endereço criou em um período. Conta tudo no banco e traz só os itens mais recentes,
/// para o pedido ao modelo não crescer com a equipe.
/// </summary>
public sealed class LerPeriodo(IBanco banco, EquipeAtual equipeAtual, IRelogio relogio)
{
    private const int MaximoDeDecisoes = 30;
    private const int MaximoDeOutros = 50;
    private const int FontesPorDecisao = 3;

    public async Task<DadosDoPeriodo> ExecutarAsync(
        DateOnly inicio, DateOnly fim, DateOnly hoje, CancellationToken cancelamento)
    {
        var equipeId = equipeAtual.Equipe.Id;
        var (desde, ate) = relogio.Periodo(inicio, fim);
        var decisoes = banco.Decisoes.Where(
            d => d.EquipeId == equipeId && d.CriadoEm >= desde && d.CriadoEm < ate);
        var acoes = banco.Acoes.Where(
            a => a.EquipeId == equipeId && a.CriadoEm >= desde && a.CriadoEm < ate);
        var documentos = banco.Documentos.Where(
            d => d.EquipeId == equipeId && d.CriadoEm >= desde && d.CriadoEm < ate);
        var atrasadas = acoes.Where(a => a.Prazo < hoje
            && (a.Status == StatusAcao.Aberta || a.Status == StatusAcao.EmAndamento));

        // Só lê: sem commit, a transação acaba aqui e devolve a conexão.
        await using var leitura = await banco.AbrirLeituraAsync(cancelamento);
        var totais = await banco.Equipes
            .Where(e => e.Id == equipeId)
            .Select(e => new TotaisDoPeriodo(
                decisoes.Count(),
                decisoes.Count(d => d.Status == StatusDecisao.Aprovada),
                decisoes.Count(d => d.Status == StatusDecisao.AguardandoAprovacao),
                decisoes.Count(d => d.Status == StatusDecisao.Rejeitada),
                acoes.Count(),
                acoes.Count(a => a.Status == StatusAcao.Concluida),
                acoes.Count(a => a.Status == StatusAcao.EmAndamento),
                acoes.Count(a => a.Status == StatusAcao.Cancelada),
                atrasadas.Count(),
                documentos.Count(),
                documentos.Count(d => d.StatusIndexacao == StatusIndexacao.Erro)))
            .SingleAsync(cancelamento);
        if (totais.SemNada)
        {
            return new(inicio, fim, totais, [], [], [], []);
        }

        var lidas = await decisoes
            .OrderByDescending(d => d.CriadoEm).ThenBy(d => d.Id)
            .Take(MaximoDeDecisoes)
            .Select(d => new DecisaoDoPeriodo(
                d.Titulo,
                d.Contexto,
                d.Justificativa,
                d.Status,
                d.ComentarioAvaliacao,
                d.Fontes.OrderBy(f => f.Ordem).Take(FontesPorDecisao).Select(f => f.TrechoId).ToList()))
            .ToListAsync(cancelamento);
        var trechoIds = lidas.SelectMany(d => d.TrechoIds).Distinct().ToList();
        var trechos = await banco.TrechosDocumento
            .Where(t => t.EquipeId == equipeId && trechoIds.Contains(t.Id))
            .Select(t => new TrechoDoPeriodo(
                t.Id, t.Documento.Titulo, t.Documento.Status, t.Secao, t.Conteudo))
            .ToListAsync(cancelamento);
        return new(
            inicio,
            fim,
            totais,
            lidas,
            [.. trechos.OrderBy(t => trechoIds.IndexOf(t.Id))],
            await acoes
                .OrderByDescending(a => a.CriadoEm).ThenBy(a => a.Id)
                .Take(MaximoDeOutros)
                .Select(a => new AcaoDoPeriodo(
                    a.Titulo,
                    a.Descricao,
                    a.Status,
                    a.Prazo,
                    a.Prazo < hoje
                        && (a.Status == StatusAcao.Aberta || a.Status == StatusAcao.EmAndamento)))
                .ToListAsync(cancelamento),
            await documentos
                .OrderByDescending(d => d.CriadoEm).ThenBy(d => d.Id)
                .Take(MaximoDeOutros)
                .Select(d => new DocumentoDoPeriodo(d.Titulo, d.Tipo, d.Status, d.ErroIndexacao))
                .ToListAsync(cancelamento));
    }
}
