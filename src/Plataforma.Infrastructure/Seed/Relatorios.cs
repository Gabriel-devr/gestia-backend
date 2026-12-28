using Plataforma.Application.Comum;
using Plataforma.Application.Relatorios;
using Plataforma.Domain.Acoes;
using Plataforma.Domain.Decisoes;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Relatorios;

namespace Plataforma.Infrastructure.Seed;

/// <summary>Relatórios prontos do Jurídico, com o texto montado aqui, sem o serviço de IA.</summary>
internal static class Relatorios
{
    /// <summary>Os últimos dois meses, o último trimestre completo e um mês antes dele acabar.</summary>
    public static IEnumerable<Relatorio> Criar(
        IReadOnlyCollection<Decisao> decisoes,
        IReadOnlyCollection<Acao> acoes,
        IReadOnlyCollection<Documento> acervo,
        IRelogio relogio,
        DatasDoSeed datas)
    {
        var hoje = relogio.Hoje;
        var mes = new DateOnly(hoje.Year, hoje.Month, 1);
        var desdeOTrimestre = ((hoje.Month - 1) % 3) + 3;
        (int Primeiro, int Ultimo, int DiasDepois)[] periodos =
        [
            (-1, -1, 1),
            (-2, -2, 3),
            (-desdeOTrimestre, 2 - desdeOTrimestre, 2),
            (-4, -4, 1),
        ];
        return periodos.Select((p, i) =>
        {
            var (inicio, fim) = (mes.AddMonths(p.Primeiro), mes.AddMonths(p.Ultimo + 1).AddDays(-1));
            var (desde, ate) = relogio.Periodo(inicio, fim);
            return Redigir(
                [.. decisoes.Where(d => DoPeriodo(d.EquipeId, d.CriadoEm)).OrderByDescending(d => d.CriadoEm)],
                [.. acoes.Where(a => DoPeriodo(a.EquipeId, a.CriadoEm))],
                [.. acervo.Where(d => DoPeriodo(d.EquipeId, d.CriadoEm)).OrderBy(d => d.CriadoEm)],
                inicio,
                fim,
                hoje,
                datas.Instante(fim.AddDays(p.DiasDepois), 17, 45),
                Ids.De(801 + i));

            bool DoPeriodo(Guid equipeId, DateTimeOffset em) =>
                equipeId == Ids.Equipe.Juridico && em >= desde && em < ate;
        });
    }

    private static Relatorio Redigir(
        List<Decisao> decisoes,
        List<Acao> acoes,
        List<Documento> documentos,
        DateOnly inicio,
        DateOnly fim,
        DateOnly hoje,
        DateTimeOffset em,
        Guid id)
    {
        var aprovadas = decisoes.Where(d => d.Status == StatusDecisao.Aprovada).ToList();
        var aguardando = decisoes.Where(d => d.Status == StatusDecisao.AguardandoAprovacao).ToList();
        var concluidas = acoes.Where(a => a.Status == StatusAcao.Concluida).ToList();
        var emAndamento = acoes.Count(a => a.Status == StatusAcao.EmAndamento);
        var atrasadas = acoes.Where(a => a.Prazo < hoje
            && a.Status is StatusAcao.Aberta or StatusAcao.EmAndamento).ToList();
        var citados = new List<Guid>();

        var paragrafos = new List<string>
        {
            "## Decisões",
            $"A equipe propôs {Contagem.Escrever(decisoes.Count, "decisão", "decisões")}."
                + (aprovadas.Count == 0
                    ? ""
                    : $" {Contar(aprovadas.Count, "foi aprovada", "foram aprovadas")}: "
                        + $"{Enumerar(aprovadas.Select(d => d.Titulo))}.{Citar(aprovadas[0])}"),
        };
        if (aguardando.Count > 0)
        {
            paragrafos.Add(
                $"{Contar(aguardando.Count, "aguarda", "aguardam")} avaliação. A mais recente: "
                    + $"{ComMinuscula(aguardando[0].Titulo)}.{Citar(aguardando[0])}");
        }

        paragrafos.Add("## Ações");
        paragrafos.Add(acoes.Count == 0
            ? "Nenhuma ação foi criada no período."
            : $"A equipe criou {Contagem.Escrever(acoes.Count, "ação", "ações")}: "
                + $"{Contagem.Escrever(concluidas.Count, "foi concluída", "foram concluídas")} e "
                + $"{Contagem.Escrever(emAndamento, "está em andamento", "estão em andamento")}."
                + (concluidas.Count == 0
                    ? ""
                    : $" Concluído: {Enumerar(concluidas.Select(a => a.Titulo))}.")
                + (atrasadas.Count == 0
                    ? " Nenhuma passou do prazo."
                    : $" {Contar(atrasadas.Count, "passou", "passaram")} do prazo: "
                        + $"{Enumerar(atrasadas.Select(a => a.Titulo))}."));
        paragrafos.Add("## Documentos");
        paragrafos.Add(documentos.Count == 0
            ? "Nenhum documento foi enviado no período."
            : $"Documentos enviados: {Juntar([.. documentos.Select(d => d.Titulo)])}."
                + string.Concat(documentos.Where(d => d.ErroIndexacao is not null)
                    .Select(d => $" A indexação de {d.Titulo} falhou. {d.ErroIndexacao}")));

        return new Relatorio(
            Ids.Equipe.Juridico,
            Ids.Pessoa.Marina,
            inicio,
            fim,
            new NumerosDoPeriodo(
                decisoes.Count, aprovadas.Count, aguardando.Count, acoes.Count, concluidas.Count,
                atrasadas.Count, documentos.Count),
            string.Join("\n\n", paragrafos),
            citados,
            em,
            id);

        // O que a primeira fonte da decisão diz, com o número dela.
        string Citar(Decisao decisao)
        {
            if (decisao.Fontes.OrderBy(f => f.Ordem).FirstOrDefault() is not { TrechoId: var trechoId })
            {
                return "";
            }

            if (!citados.Contains(trechoId))
            {
                citados.Add(trechoId);
            }

            return $" {Conversas.Afirmacao(trechoId)} [{citados.IndexOf(trechoId) + 1}]";
        }
    }

    private static string Contar(int total, string singular, string plural) =>
        Contagem.ComMaiuscula(Contagem.Escrever(total, singular, plural));

    private static string ComMinuscula(string texto) => char.ToLowerInvariant(texto[0]) + texto[1..];

    private static string Enumerar(IEnumerable<string> titulos) => Juntar([.. titulos.Select(ComMinuscula)]);

    /// <summary>"a, b e c".</summary>
    private static string Juntar(string[] itens) => itens.Length < 2
        ? string.Concat(itens)
        : $"{string.Join(", ", itens[..^1])} e {itens[^1]}";
}
