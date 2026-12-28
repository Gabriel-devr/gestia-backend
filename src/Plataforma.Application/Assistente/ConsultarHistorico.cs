using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Banco;
using Plataforma.Application.Comum;
using Plataforma.Application.Equipes;
using Plataforma.Application.Fontes;
using Plataforma.Domain.Consultas;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;

namespace Plataforma.Application.Assistente;

/// <summary>O que já foi perguntado na equipe do endereço, e o que dá para perguntar.</summary>
public sealed class ConsultarHistorico(
    IBanco banco, EquipeAtual equipeAtual, IUsuarioAtual atual, MontarFontes montar)
{
    /// <summary>Cada documento traz as suas. Sem um limite, a lista cresceria com o acervo.</summary>
    private const int MaximoDeSugestoes = 6;

    /// <summary>Da mais recente para a mais antiga.</summary>
    public Task<List<ConsultaDaEquipe>> ListarAsync(CancellationToken cancelamento) =>
        VerAsync(Visiveis().OrderByDescending(c => c.CriadoEm).ThenBy(c => c.Id), cancelamento);

    public async Task<Result<ConsultaDaEquipe>> ObterAsync(
        Guid consultaId, CancellationToken cancelamento) =>
        await VerAsync(Visiveis().Where(c => c.Id == consultaId), cancelamento) is [var consulta]
            ? consulta
            : FalhasDoAssistente.NaoExiste;

    /// <summary>As mais recentes, só de documentos que ainda servem às respostas.</summary>
    public async Task<IReadOnlyList<string>> SugerirAsync(CancellationToken cancelamento)
    {
        var equipeId = equipeAtual.Equipe.Id;
        return await banco.PerguntasSugeridas
            .Where(p => p.EquipeId == equipeId
                && p.Documento.Status == StatusDocumento.Vigente
                && p.Documento.StatusIndexacao == StatusIndexacao.Indexado)
            .OrderByDescending(p => p.CriadoEm).ThenBy(p => p.Id)
            .Select(p => p.Pergunta)
            .Take(MaximoDeSugestoes)
            .ToListAsync(cancelamento);
    }

    /// <summary>
    /// Os trechos citados nas consultas da própria pessoa, sem repetir, na ordem do histórico dela.
    /// </summary>
    /// <param name="busca">Parte do título do documento ou do trecho. Nula ou vazia para todos.</param>
    public async Task<IReadOnlyList<TrechoFonte>> ListarCitadosAsync(
        string? busca, CancellationToken cancelamento)
    {
        var equipeId = equipeAtual.Equipe.Id;
        var citados = (await banco.CitacoesConsulta
                .Where(c => c.EquipeId == equipeId && c.Consulta.UsuarioId == atual.Id)
                .OrderByDescending(c => c.Consulta.CriadoEm).ThenBy(c => c.ConsultaId).ThenBy(c => c.Ordem)
                .Select(c => c.TrechoId)
                .ToListAsync(cancelamento))
            .Distinct().ToList();
        var fontes = await montar.ExecutarAsync(citados, cancelamento);

        // Aqui, e não no banco: lá, as maiúsculas com acento dependem do idioma do servidor.
        var procurado = busca?.Trim().ToLowerInvariant() ?? "";
        return
        [
            .. citados.Select(id => fontes[id]).Where(f => $"{f.DocumentoTitulo} {f.Trecho}"
                .ToLowerInvariant().Contains(procurado, StringComparison.Ordinal)),
        ];
    }

    /// <summary>O Colaborador vê só as próprias. O Diretor e o Admin, as da equipe.</summary>
    private IQueryable<Consulta> Visiveis()
    {
        var equipeId = equipeAtual.Equipe.Id;
        var veTodas = atual.Papel == PapelSistema.Admin || equipeAtual.Papel == PapelEquipe.Diretor;
        var daEquipe = banco.Consultas.Where(c => c.EquipeId == equipeId);
        return veTodas ? daEquipe : daEquipe.Where(c => c.UsuarioId == atual.Id);
    }

    private async Task<List<ConsultaDaEquipe>> VerAsync(
        IQueryable<Consulta> consultas, CancellationToken cancelamento)
    {
        var linhas = await consultas
            .Select(c => new
            {
                c.Id,
                c.EquipeId,
                EquipeNome = c.Equipe.Nome,
                Usuario = new Pessoa(c.UsuarioId, c.Usuario.Nome),
                c.Pergunta,
                c.Resposta,
                c.EncontrouEvidencia,
                Citacoes = c.Citacoes.OrderBy(x => x.Ordem).Select(x => new { x.TrechoId, x.Ordem }).ToList(),
                c.CriadoEm,
            })
            .ToListAsync(cancelamento);
        var fontes = await montar.ExecutarAsync(
            [.. linhas.SelectMany(l => l.Citacoes.Select(c => c.TrechoId))], cancelamento);
        return
        [
            .. linhas.Select(l => new ConsultaDaEquipe(
                l.Id,
                l.EquipeId,
                l.EquipeNome,
                l.Usuario,
                l.Pergunta,
                l.Resposta,
                l.EncontrouEvidencia,
                [.. l.Citacoes.Select(c => new Citacao(fontes[c.TrechoId], c.Ordem))],
                l.CriadoEm)),
        ];
    }
}
