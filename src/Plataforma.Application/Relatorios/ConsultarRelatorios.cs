using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Equipes;
using Plataforma.Application.Fontes;
using Plataforma.Domain.Relatorios;

namespace Plataforma.Application.Relatorios;

/// <summary>Lê os relatórios da equipe do endereço.</summary>
public sealed class ConsultarRelatorios(IBanco banco, EquipeAtual equipeAtual, MontarFontes montar)
{
    /// <summary>Do mais recente para o mais antigo, sem o texto.</summary>
    public async Task<IReadOnlyList<ResumoDeRelatorio>> ListarAsync(CancellationToken cancelamento) =>
        await DaEquipe()
            .OrderByDescending(r => r.CriadoEm).ThenBy(r => r.Id)
            .Select(r => new ResumoDeRelatorio(
                r.Id, r.EquipeId, r.Equipe.Nome, r.Tipo, r.PeriodoInicio, r.PeriodoFim,
                new Pessoa(r.GeradoPorId, r.GeradoPor.Nome), r.CriadoEm))
            .ToListAsync(cancelamento);

    public async Task<Result<RelatorioDaEquipe>> ObterAsync(
        Guid relatorioId, CancellationToken cancelamento)
    {
        var lido = await DaEquipe().AsNoTracking()
            .Where(r => r.Id == relatorioId)
            .Select(r => new
            {
                Relatorio = r,
                EquipeNome = r.Equipe.Nome,
                GeradoPor = r.GeradoPor.Nome,
                TrechoIds = r.Fontes.OrderBy(f => f.Ordem).Select(f => f.TrechoId).ToList(),
            })
            .SingleOrDefaultAsync(cancelamento);
        if (lido is null)
        {
            return FalhasDeRelatorio.NaoExiste;
        }

        var (relatorio, numeros) = (lido.Relatorio, lido.Relatorio.Numeros);
        var fontes = await montar.ExecutarAsync(lido.TrechoIds, cancelamento);
        return new RelatorioDaEquipe(
            new(
                relatorio.Id, relatorio.EquipeId, lido.EquipeNome, relatorio.Tipo, relatorio.PeriodoInicio,
                relatorio.PeriodoFim, new Pessoa(relatorio.GeradoPorId, lido.GeradoPor), relatorio.CriadoEm),
            new(
                numeros.DecisoesPropostas, numeros.DecisoesAprovadas, numeros.DecisoesAguardando,
                numeros.Acoes, numeros.AcoesConcluidas, numeros.AcoesAtrasadas, numeros.DocumentosEnviados),
            relatorio.ConteudoMarkdown,
            [.. lido.TrechoIds.Select(t => fontes[t])]);
    }

    private IQueryable<Relatorio> DaEquipe()
    {
        var equipeId = equipeAtual.Equipe.Id;
        return banco.Relatorios.Where(r => r.EquipeId == equipeId);
    }
}
