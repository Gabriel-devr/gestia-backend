using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Acoes;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Decisoes;
using Plataforma.Application.Documentos;
using Plataforma.Application.Equipes;
using Plataforma.Domain.Acoes;
using Plataforma.Domain.Documentos;

namespace Plataforma.Application.Paineis;

/// <summary>O que está parado em uma equipe, e os números da empresa.</summary>
public sealed class MontarPaineis(
    IBanco banco,
    EquipeAtual equipeAtual,
    IUsuarioAtual atual,
    ConsultarDecisoes decisoes,
    ConsultarAcoes acoes,
    IRelogio relogio)
{
    /// <summary>Os totais são o tamanho das listas, para nunca discordarem delas.</summary>
    public async Task<PainelEquipe> DaEquipeAsync(CancellationToken cancelamento)
    {
        var equipe = equipeAtual.Equipe;
        var hoje = relogio.Hoje;
        var pendentes = await decisoes.ListarPendentesAsync(cancelamento);
        var abertas = await acoes.ListarParaAcompanharAsync(hoje, cancelamento);
        var atrasadas = abertas.FindAll(a => a.Prazo < hoje);
        var emAndamento = abertas.FindAll(a => a.Status == StatusAcao.EmAndamento);
        var comErro = await ListarComErroAsync(
            banco.Documentos.Where(d => d.EquipeId == equipe.Id), cancelamento);
        return new PainelEquipe(
            equipe.Id,
            equipe.Nome,
            new(pendentes.Count, atrasadas.Count, emAndamento.Count, comErro.Count),
            pendentes,
            atrasadas,
            emAndamento,
            comErro);
    }

    public async Task<PainelEmpresa> DaEmpresaAsync(CancellationToken cancelamento)
    {
        var (inicio, fim) = relogio.MesAtual;
        var totais = await banco.Organizacoes
            .Where(o => o.Id == atual.OrganizacaoId)
            .Select(o => new TotaisDaEmpresa(
                banco.Usuarios.Count(u => u.OrganizacaoId == o.Id),
                banco.Equipes.Count(e => e.OrganizacaoId == o.Id),
                banco.Documentos.Count(d => d.Equipe.OrganizacaoId == o.Id),
                banco.Documentos.Count(d => d.Equipe.OrganizacaoId == o.Id
                    && d.CriadoEm >= inicio && d.CriadoEm < fim),
                banco.Consultas.Count(c => c.Equipe.OrganizacaoId == o.Id
                    && c.CriadoEm >= inicio && c.CriadoEm < fim),
                banco.Decisoes.Count(d => d.Equipe.OrganizacaoId == o.Id
                    && d.CriadoEm >= inicio && d.CriadoEm < fim)))
            .SingleAsync(cancelamento);
        var comErro = await ListarComErroAsync(
            banco.Documentos.Where(d => d.Equipe.OrganizacaoId == atual.OrganizacaoId), cancelamento);
        return new PainelEmpresa(totais, comErro);
    }

    /// <summary>Só os vigentes: o alerta some quando alguém revoga ou substitui o documento.</summary>
    private static Task<List<DocumentoDaEquipe>> ListarComErroAsync(
        IQueryable<Documento> documentos, CancellationToken cancelamento) =>
        ConsultarDocumentos.Ver(documentos
                .Where(d => d.Status == StatusDocumento.Vigente
                    && d.StatusIndexacao == StatusIndexacao.Erro)
                .OrderByDescending(d => d.CriadoEm).ThenBy(d => d.Id))
            .ToListAsync(cancelamento);
}
