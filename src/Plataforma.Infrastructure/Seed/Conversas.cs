using Plataforma.Application.Assistente;
using Plataforma.Application.Indexacao;
using Plataforma.Domain.Consultas;
using Plataforma.Domain.Documentos;

namespace Plataforma.Infrastructure.Seed;

/// <summary>Trechos fictícios dos documentos, e o que já foi perguntado sobre eles.</summary>
internal static class Conversas
{
    private const string Aditivo = "Quem aprova um aditivo de contrato?";
    private const string Cotacoes = "Quantas cotações uma compra acima de R$ 10 mil exige?";

    private static readonly Citado[] Citados =
    [
        new(401, 312, 4, "passo 7",
            Antes: [
                "7. Aprovação de aditivos.",
                "O gestor registra o aditivo no sistema de contratos, com a justificativa técnica e o impacto no valor total.",
            ],
            "Aditivos de até R$ 50.000,00 podem ser aprovados diretamente pelo gestor do contrato, dispensada a revisão jurídica.",
            Depois: [
                "Acima desse valor, aplica-se a Política de Compras vigente. O gestor anexa o parecer do Jurídico antes da assinatura.",
                "8. Arquivamento",
                "O aditivo assinado é arquivado em até 2 dias úteis.",
            ],
            "O gestor do contrato aprova aditivos de até R$ 50 mil, sem revisão jurídica."),
        new(402, 311, 12, "seção 4.3",
            Antes: ["4.3 Aditivos contratuais."],
            "Aditivos com valor superior a R$ 50.000,00 serão submetidos ao Jurídico, que terá até 5 (cinco) dias úteis para emitir parecer.",
            Depois: ["O prazo começa a contar quando o pedido chega completo, com a minuta do aditivo."],
            "Acima desse valor, o aditivo vai para o Jurídico, que tem até 5 dias úteis para emitir parecer."),
        new(403, 311, 9, "seção 3.2",
            Antes: ["3.2 Cotações."],
            "Compras acima de R$ 10.000,00 exigem ao menos três cotações registradas no processo.",
            Depois: ["A dispensa de cotação depende de justificativa aprovada pela direção da equipe."],
            "Uma compra acima de R$ 10 mil exige ao menos três cotações registradas no processo."),
        new(404, 311, 7, "seção 2.5",
            Antes: ["2.5 Itens de consumo contínuo."],
            "Itens de consumo contínuo podem ser contratados por até 12 meses, mediante cotação com três fornecedores.",
            Depois: ["O contrato informa a quantidade mensal prevista e o índice de reajuste."],
            "Sim. Itens de consumo contínuo podem ter contrato de até 12 meses, com cotação de três fornecedores."),
        new(405, 313, 2, "item 3",
            Antes: ["3. Consumo de materiais."],
            "O consumo médio de cimento foi de 320 sacos por mês no último trimestre.",
            Depois: ["A equipe vai comparar a compra semanal com um contrato anual."],
            "O consumo médio de cimento foi de 320 sacos por mês no último trimestre."),
        new(406, 315, 3, "passo 2",
            Antes: ["2. Prazo de entrega."],
            "Sem prazo definido no pedido, o fornecedor entrega o material em até 15 dias úteis.",
            Depois: ["O atraso é registrado na avaliação do fornecedor."],
            "Sem prazo definido no pedido, a entrega é em até 15 dias úteis."),
        new(411, 305, 9, "cláusula 4",
            Antes: [
                "4. Cláusulas de multa",
                "Toda minuta informa a multa por rescisão e por atraso, sempre em percentual do valor total do contrato.",
            ],
            "Multas rescisórias acima de 10% do valor do contrato dependem de parecer prévio do Jurídico.",
            Depois: [
                "O parecer é pedido antes da assinatura. Multas por atraso seguem o limite legal e não precisam de parecer.",
                "5. Reajuste",
                "O índice de reajuste padrão é o IPCA acumulado em 12 meses.",
            ],
            "Multas rescisórias acima de 10% do contrato dependem de parecer do Jurídico."),
        new(412, 305, 5, "cláusula 2",
            Antes: ["2. Assinatura do contrato"],
            "A assinatura eletrônica qualificada tem o mesmo valor da assinatura em papel.",
            Depois: ["As duas partes usam certificado digital válido na data da assinatura."],
            "O Manual de Cláusulas já aceita contrato assinado eletronicamente."),
        new(413, 305, 2, "cláusula 1",
            Antes: ["1. Minuta padrão"],
            "A minuta padrão é revisada uma vez por ano, em janeiro.",
            Depois: ["Mudanças fora dessa data dependem da direção do Jurídico."],
            "A minuta padrão é revisada uma vez por ano, em janeiro."),
        new(414, 304, 4, "passo 7",
            Antes: [
                "7. Aprovação de aditivos.",
                "O gestor registra o aditivo no sistema de contratos, com a justificativa técnica e o impacto no valor total.",
            ],
            "O gestor anexa o parecer do Jurídico antes da assinatura.",
            Depois: [
                "8. Arquivamento",
                "O aditivo assinado é arquivado em até 2 dias úteis.",
            ],
            "O gestor anexa o parecer do Jurídico antes da assinatura."),
        new(415, 304, 2, "passo 1",
            Antes: ["1. Gestor do contrato."],
            "Todo contrato tem um gestor nomeado antes da assinatura.",
            Depois: ["O nome do gestor fica registrado no sistema de contratos."],
            "O procedimento pede um gestor nomeado antes da assinatura."),
        new(416, 304, 5, "passo 8",
            Antes: ["8. Arquivamento."],
            "O aditivo assinado é arquivado em até 2 dias úteis.",
            Depois: ["Os pareceres seguem o mesmo prazo."],
            "O aditivo assinado é arquivado em até 2 dias úteis."),
        new(417, 303, 12, "seção 4.3",
            Antes: ["4.3 Aditivos contratuais."],
            "Aditivos com valor superior a R$ 50.000,00 serão submetidos ao Jurídico, que terá até 5 (cinco) dias úteis para emitir parecer.",
            Depois: [],
            "Aditivos acima de R$ 50 mil vão para o Jurídico, que tem até 5 dias úteis para emitir parecer."),
        new(418, 306, 11, "seção 4.3",
            Antes: ["4.3 Aditivos contratuais."],
            "Aditivos com valor superior a R$ 30.000,00 serão submetidos ao Jurídico.",
            Depois: [],
            "Aditivos acima de R$ 30 mil vão para o Jurídico."),
        new(421, 322, 3, "item 2",
            Antes: ["2. Revisão da lista."],
            "A lista de materiais é conferida com o memorial a cada revisão do projeto.",
            Depois: [],
            "A lista de materiais é conferida com o memorial a cada revisão do projeto."),
        new(422, 323, 6, "passo 3",
            Antes: ["3. Fechamento da medição."],
            "A medição da obra é fechada até o quinto dia útil do mês seguinte.",
            Depois: [],
            "A medição da obra é fechada até o quinto dia útil do mês seguinte."),
        new(431, 331, 8, "capítulo 3",
            Antes: ["3. Poda de inverno."],
            "A poda de formação é feita entre junho e agosto.",
            Depois: [],
            "A poda de formação é feita entre junho e agosto."),
    ];

    /// <summary>
    /// O id começa em 451 e segue esta ordem, que é a da tela. A data é a do documento mais novo da equipe
    /// que tem sugestão.
    /// </summary>
    private static readonly (int Documento, string Data, string Pergunta)[] Sugestoes =
    [
        (312, "2026-03-12", Aditivo),
        (311, "2026-03-12", "Qual é o prazo do Jurídico para emitir parecer?"),
        (311, "2026-03-12", Cotacoes),
        (305, "2026-03-10", "Quando uma multa rescisória precisa de parecer?"),
        (305, "2026-03-10", "Contrato assinado eletronicamente é válido?"),
        (304, "2026-03-10", "Quem precisa ser nomeado antes de assinar um contrato?"),
        (323, "2026-12-09", "Até quando a medição da obra é fechada?"),
        (322, "2026-12-09", "Quando conferir a lista de materiais?"),
    ];

    /// <summary>Os trechos de cada documento que tem algum, na ordem do texto.</summary>
    public static IReadOnlyDictionary<Guid, List<TrechoDocumento>> CriarTrechos(
        IEnumerable<Documento> acervo)
    {
        var porId = acervo.ToDictionary(d => d.Id);
        return Citados.GroupBy(c => porId[Ids.De(c.Documento)]).ToDictionary(
            d => d.Key.Id, d => CriarTrechos(d.Key, d.OrderBy(c => c.Pagina)));
    }

    public static IEnumerable<PerguntaSugerida> CriarSugestoes(
        IEnumerable<Documento> acervo, DatasDoSeed datas)
    {
        var porId = acervo.ToDictionary(d => d.Id);
        return Sugestoes.Select((s, i) => new PerguntaSugerida(
            porId[Ids.De(s.Documento)], s.Pergunta, datas.Instante(s.Data, 8, 50), Ids.De(451 + i)));
    }

    /// <summary>As perguntas do Rafael, da mais recente para a mais antiga.</summary>
    public static IEnumerable<Consulta> CriarConsultas(DatasDoSeed datas) =>
    [
        Perguntada(501, Aditivo, datas.Instante("2026-12-22", 14, 20), 401, 402),
        Perguntada(
            502, "Qual é o limite de diária em viagem internacional?",
            datas.Instante("2026-12-22", 10, 5)),
        Perguntada(503, Cotacoes, datas.Instante("2026-12-17", 15, 40), 403),
        Perguntada(
            504, "Compra de cimento por contrato anual é permitida?",
            datas.Instante("2026-12-14", 9, 15), 404, 405),
    ];

    /// <summary>O que o trecho sustenta em um texto.</summary>
    public static string Afirmacao(Guid trechoId) =>
        Citados.Single(c => Ids.De(c.Numero) == trechoId).Afirmacao;

    private static Consulta Perguntada(
        int numero, string pergunta, DateTimeOffset em, params int[] citados) => new(
            Ids.Equipe.Compras,
            Ids.Pessoa.Rafael,
            pergunta,
            citados.Length == 0
                ? RespostaRedigida.NaoEncontrei.Texto
                : string.Join(' ', citados.Select(
                    (c, i) => $"{Citados.Single(t => t.Numero == c).Afirmacao} [{i + 1}]")),
            citados.Select(Ids.De),
            em,
            Ids.De(numero));

    private static List<TrechoDocumento> CriarTrechos(Documento documento, IEnumerable<Citado> citados)
    {
        var trechos = new List<TrechoDocumento>();
        foreach (var citado in citados)
        {
            // Os vizinhos do trecho 401 são o 4011, o 4012 e assim por diante.
            var vizinho = citado.Numero * 10;
            var secao = citado.Secao;
            Acrescentar(citado.Antes[0], ehTitulo: true, ++vizinho);
            foreach (var texto in citado.Antes.Skip(1))
            {
                Acrescentar(texto, ehTitulo: false, ++vizinho);
            }

            Acrescentar(citado.Conteudo, ehTitulo: false, citado.Numero);
            foreach (var texto in citado.Depois)
            {
                var ehTitulo = char.IsAsciiDigit(texto[0]);
                secao = ehTitulo ? Titulos.Secao(texto) : secao;
                Acrescentar(texto, ehTitulo, ++vizinho);
            }

            void Acrescentar(string texto, bool ehTitulo, int numero) => trechos.Add(new TrechoDocumento(
                documento, trechos.Count + 1, citado.Pagina, secao, texto, ehTitulo, documento.CriadoEm,
                Ids.De(numero)));
        }

        return trechos;
    }

    /// <param name="Antes">O primeiro é o título da seção.</param>
    /// <param name="Depois">O que começa com número é o título da seção seguinte.</param>
    /// <param name="Afirmacao">O que o trecho sustenta em uma resposta.</param>
    private sealed record Citado(
        int Numero,
        int Documento,
        int Pagina,
        string Secao,
        string[] Antes,
        string Conteudo,
        string[] Depois,
        string Afirmacao);
}
