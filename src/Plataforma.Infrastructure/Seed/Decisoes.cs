using Plataforma.Domain.Acoes;
using Plataforma.Domain.Decisoes;
using Plataforma.Domain.Documentos;
using static Plataforma.Infrastructure.Seed.Ids;

namespace Plataforma.Infrastructure.Seed;

/// <summary>O que as equipes de exemplo decidiram e o que ficou para fazer.</summary>
internal static class Decisoes
{
    private const string ComoEsta = "Manter como está.";
    private const StatusAcao Aberta = StatusAcao.Aberta;
    private const StatusAcao EmAndamento = StatusAcao.EmAndamento;

    private static readonly Proposta[] DeCompras =
    [
        new(601, Pessoa.Rafael, "2026-12-22 14:32", [401, 402])
        {
            Titulo = "Encaminhar aditivos acima de R$ 50 mil ao Jurídico",
            Contexto = "Recebemos três aditivos neste mês, e a equipe teve dúvida sobre quem aprova cada um. O da Construtora Vale Norte é de R$ 82 mil.",
            Alternativas = "Enviar todo aditivo ao Jurídico, ou enviar só os acima de R$ 50 mil, como prevê a política.",
            Justificativa = "A política vigente exige revisão do Jurídico acima de R$ 50 mil. Abaixo disso, o gestor aprova e a compra não atrasa.",
            Consulta = 501,
        },
        new(602, Pessoa.Rafael, "2026-12-14 10:10", [404, 405])
        {
            Titulo = "Comprar cimento por contrato anual",
            Contexto = "Compramos cimento toda semana, com preços diferentes. No último trimestre, o consumo médio foi de 320 sacos por mês.",
            Alternativas = "Continuar comprando por demanda, ou fechar um contrato de 12 meses com um fornecedor.",
            Justificativa = "O consumo é constante, e a política permite contrato anual para itens de uso contínuo.",
            Consulta = 504,
            Rejeitada = "2026-12-16 11:20",
            Comentario = "Falta comparar com a compra por demanda. Inclua as cotações dos três fornecedores e proponha de novo.",
        },
        new(603, Pessoa.Rafael, "2026-12-07 16:05", [403])
        {
            Titulo = "Exigir três cotações acima de R$ 10 mil",
            Contexto = "Parte das compras acima de R$ 10 mil foi fechada com uma única cotação.",
            Alternativas = "Manter a cotação única para fornecedores antigos, ou exigir três cotações em todos os casos.",
            Justificativa = "A política já prevê três cotações, e a comparação ajuda a negociar o preço.",
            Aprovada = "2026-12-09 09:30",
            Comentario = "Aprovado. Vale a partir de janeiro.",
        },
        new(604, Pessoa.Rafael, "2026-11-23 14:00", [406])
        {
            Titulo = "Padronizar o prazo de entrega em 15 dias úteis",
            Contexto = "Cada pedido saía com um prazo diferente, e a obra não conseguia se planejar.",
            Alternativas = "Negociar o prazo a cada pedido, ou adotar o prazo do procedimento.",
            Justificativa = "O procedimento de recebimento já usa 15 dias úteis como referência.",
            Aprovada = "2026-11-24 10:15",
        },
        new(605, Pessoa.Tiago, "2026-12-10 11:00", [402])
        {
            Titulo = "Encaminhar aditivos da Vale Norte",
            Contexto = "A Construtora Vale Norte pediu um aditivo de R$ 82 mil no contrato da Obra Sul.",
            Alternativas = "Aprovar pelo gestor do contrato, ou enviar ao Jurídico.",
            Justificativa = "O valor passa de R$ 50 mil, então a política pede o parecer do Jurídico.",
            Aprovada = "2026-12-11 09:10",
            Comentario = "Aprovado. Envie nesta semana.",
        },
        new(606, Pessoa.Joao, "2026-12-03 15:25", [401])
        {
            Titulo = "Padronizar o pedido de aditivo",
            Contexto = "Os pedidos chegam por e-mail, sem o impacto no valor do contrato.",
            Alternativas = "Manter o e-mail livre, ou usar um modelo com os campos obrigatórios.",
            Justificativa = "O procedimento já pede a justificativa técnica e o impacto no valor total.",
            Aprovada = "2026-12-04 10:40",
            Comentario = "Aprovado. O Rafael prepara o modelo.",
        },
    ];

    private static readonly Proposta[] DoJuridico =
    [
        new(611, Pessoa.Camila, "2026-12-21 16:20", [411, 414])
        {
            Titulo = "Exigir parecer para contratos com multa acima de 10%",
            Contexto = "Dois contratos deste semestre foram assinados com multa de 15% e 20% sem passar pelo Jurídico. O Procedimento de Gestão de Contratos não diz o que fazer nesses casos.",
            Alternativas = "Limitar a multa a 10% em todos os contratos. Pedir parecer só acima de R$ 50 mil, qualquer que seja a multa.",
            Justificativa = "O Manual de Cláusulas já pede parecer acima de 10%. Falta tornar isso obrigatório antes da assinatura.",
        },
        new(612, Pessoa.Lucas, "2026-12-18 11:45", [416])
        {
            Titulo = "Arquivar aditivos assinados em até 2 dias úteis",
            Contexto = "Aditivos assinados em novembro só entraram na base semanas depois.",
            Alternativas = "Arquivar uma vez por mês. Deixar o prazo a critério de cada gestor.",
            Justificativa = "O procedimento já prevê 2 dias úteis, e a consulta fica confiável.",
        },
        // Proposta pela única diretora da equipe: serve para ver a avaliação bloqueada.
        new(613, Pessoa.Marina, "2026-12-17 10:05", [413])
        {
            Titulo = "Revisar a minuta padrão de contrato em janeiro",
            Contexto = "A minuta atual é de janeiro de 2026 e ainda não prevê assinatura digital, aprovada neste mês.",
            Alternativas = "Fazer um anexo só para assinatura digital. Esperar a revisão geral de julho.",
            Justificativa = "O Manual de Cláusulas já prevê uma revisão por ano, em janeiro. Fazer tudo junto evita dois modelos em uso.",
        },
        new(614, Pessoa.Camila, "2026-12-14 09:50", [412, 414])
        {
            Titulo = "Adotar assinatura digital em todos os contratos",
            Contexto = "A coleta de assinaturas em papel leva, em média, nove dias.",
            Alternativas = "Manter o papel nos contratos acima de R$ 50 mil. Usar só com fornecedores novos.",
            Justificativa = "A assinatura eletrônica tem o mesmo valor e reduz a espera para um dia.",
            Aprovada = "2026-12-16 15:10",
            Comentario = "Aprovado. Começamos pelos contratos novos.",
        },
        new(615, Pessoa.Paula, "2026-12-08 14:35", [415])
        {
            Titulo = "Definir gestor para cada contrato ativo",
            Contexto = "Onze contratos ativos estão sem gestor registrado no sistema.",
            Alternativas = "Deixar a gestão com o Jurídico. Nomear só nos contratos acima de R$ 50 mil.",
            Justificativa = "O procedimento pede um gestor em todo contrato, e sem ele os prazos vencem.",
            Aprovada = "2026-12-10 10:00",
            Comentario = "Aprovado. Quero a lista completa ainda neste ano.",
        },
        new(616, Pessoa.Lucas, "2026-12-02 10:20", [416])
        {
            Titulo = "Guardar pareceres na base da equipe",
            Contexto = "Os pareceres ficam no e-mail de quem escreveu e se perdem quando alguém sai.",
            Alternativas = "Manter uma pasta na rede. Guardar só os pareceres de contratos grandes.",
            Justificativa = "Na base, o assistente encontra o parecer e cita a página.",
            Aprovada = "2026-12-03 16:45",
            Comentario = "Aprovado. Use o modelo de parecer.",
        },
        new(621, Pessoa.Paula, "2026-11-23 13:30", [417])
        {
            Titulo = "Dispensar parecer em aditivos de prazo",
            Contexto = "Metade dos aditivos do trimestre só mudou a data de entrega.",
            Alternativas = "Manter o parecer em todos os aditivos.",
            Justificativa = "Sem mudança de valor, o parecer costuma repetir o anterior.",
            Rejeitada = "2026-11-25 11:00",
            Comentario = "Aditivo de prazo também muda obrigações. O parecer continua.",
        },
        new(622, Pessoa.Lucas, "2026-11-05 09:40", [415])
        {
            Titulo = "Renovar contratos automaticamente",
            Contexto = "Três contratos venceram antes de a renovação ficar pronta.",
            Alternativas = "Avisar o gestor 60 dias antes do vencimento.",
            Justificativa = "A renovação automática evita que o serviço pare.",
            Rejeitada = "2026-11-09 17:05",
            Comentario = "Toda renovação precisa de revisão do preço e da multa.",
        },
        new(630, Pessoa.Paula, "2026-11-10 09:00", [415])
        {
            Titulo = "Avisar o gestor 60 dias antes do vencimento",
            Contexto = "Três contratos venceram sem aviso neste semestre.",
            Justificativa = "Dois meses bastam para renegociar ou cotar de novo.",
            Aprovada = "2026-11-12 15:00",
        },
        new(631, Pessoa.Daniela, "2026-10-20 09:00", [415])
        {
            Titulo = "Usar a mesma cláusula de proteção de dados em todas as minutas",
            Contexto = "Há quatro redações diferentes em uso.",
            Justificativa = "Uma só redação simplifica a revisão e reduz o risco.",
            Aprovada = "2026-10-22 15:00",
        },
        new(632, Pessoa.Igor, "2026-10-06 09:00", [415])
        {
            Titulo = "Concentrar as notificações extrajudiciais no Jurídico",
            Contexto = "Cada área envia as próprias notificações, sem registro central.",
            Justificativa = "O Jurídico guarda o comprovante e controla o prazo de resposta.",
            Aprovada = "2026-10-07 15:00",
        },
        new(633, Pessoa.Camila, "2026-09-15 09:00", [415])
        {
            Titulo = "Pedir seguro-garantia em obras acima de R$ 500 mil",
            Contexto = "Uma obra parou neste ano sem garantia contratada.",
            Justificativa = "O seguro cobre a conclusão se a construtora deixar a obra.",
            Aprovada = "2026-09-17 15:00",
        },
        new(634, Pessoa.Bruno, "2026-08-25 09:00", [415])
        {
            Titulo = "Numerar os contratos por ano e equipe",
            Contexto = "Contratos diferentes têm o mesmo número em planilhas separadas.",
            Justificativa = "A numeração única evita confundir contratos.",
            Aprovada = "2026-08-26 15:00",
        },
        new(635, Pessoa.Renata, "2026-08-04 09:00", [415])
        {
            Titulo = "Revisar as procurações a cada seis meses",
            Contexto = "Duas procurações de pessoas que saíram continuavam válidas.",
            Justificativa = "A revisão semestral encontra o problema a tempo.",
            Aprovada = "2026-08-06 15:00",
        },
        new(636, Pessoa.Lucas, "2026-07-14 09:00", [415])
        {
            Titulo = "Registrar o motivo de cada rescisão",
            Contexto = "Não sabemos por que contratos parecidos terminam antes do prazo.",
            Justificativa = "Com o motivo registrado, a próxima negociação começa melhor.",
            Aprovada = "2026-07-16 15:00",
        },
        new(637, Pessoa.Igor, "2026-06-16 09:00", [415])
        {
            Titulo = "Padronizar o índice de reajuste no IPCA",
            Contexto = "Contratos do mesmo fornecedor usam índices diferentes.",
            Justificativa = "O manual já adota o IPCA como padrão.",
            Aprovada = "2026-06-18 15:00",
        },
        new(638, Pessoa.Bruno, "2026-05-19 09:00", [415])
        {
            Titulo = "Exigir duas testemunhas nos contratos em papel",
            Contexto = "Parte dos contratos foi arquivada sem testemunhas.",
            Justificativa = "Com duas testemunhas, o contrato pode ser cobrado diretamente.",
            Aprovada = "2026-05-20 15:00",
        },
    ];

    private static readonly Proposta[] DeProjetos =
    [
        new(651, Pessoa.Fabio, "2026-12-16 09:20", [421])
        {
            Titulo = "Conferir a lista de materiais antes de cada compra",
            Contexto = "A lista da Obra Sul mudou duas vezes depois do pedido.",
            Justificativa = "A conferência evita comprar o que saiu do projeto.",
        },
        new(652, De(143), "2026-12-14 15:15", [422])
        {
            Titulo = "Antecipar a medição da Obra Sul",
            Contexto = "O fechamento de dezembro cai no recesso.",
            Justificativa = "Medir antes do recesso mantém o pagamento em dia.",
        },
        new(653, De(145), "2026-12-09 10:30", [421])
        {
            Titulo = "Compatibilizar os projetos toda semana",
            Contexto = "Dois conflitos entre estrutura e hidráulica só apareceram na obra.",
            Justificativa = "A revisão semanal encontra o conflito ainda no papel.",
            Aprovada = "2026-12-10 14:00",
            Comentario = "Aprovado. Às segundas.",
        },
        new(654, Pessoa.Fabio, "2026-12-03 11:10", [422])
        {
            Titulo = "Publicar o cronograma revisado às sextas-feiras",
            Contexto = "Cada área trabalhava com uma versão do cronograma.",
            Justificativa = "Um dia fixo deixa claro qual versão vale.",
            Aprovada = "2026-12-04 09:00",
        },
    ];

    private static readonly Tarefa[] TarefasDeCompras =
    [
        new(701, Pessoa.Rafael, "2026-12-11", "2026-12-18", "Enviar o aditivo da Vale Norte ao Jurídico", 605)
        {
            Descricao = "Com a minuta e o impacto no valor total.",
        },
        new(702, Pessoa.Rafael, "2026-12-04", "2026-12-21", "Atualizar a lista de fornecedores homologados")
        {
            Descricao = "Retirar quem está com a documentação vencida.",
            Status = EmAndamento,
        },
        new(703, Pessoa.Rafael, "2026-12-14", "2026-12-23", "Pedir três cotações para o transporte de vergalhões", 603),
        new(704, Pessoa.Rafael, "2026-12-16", "2027-01-08", "Montar o calendário de renovações de contratos"),
        new(705, Pessoa.Rafael, "2026-12-04", "2027-01-15", "Publicar o modelo de justificativa de aditivo", 606),
        new(706, Pessoa.Tiago, "2026-12-15", "2027-01-12", "Comparar os fretes da Obra Sul") { Status = EmAndamento },
    ];

    private static readonly Tarefa[] TarefasDeProjetos =
    [
        new(711, Pessoa.Rafael, "2026-12-15", "2026-12-24", "Revisar a lista de materiais da Obra Sul")
        {
            Descricao = "Conferir com o memorial enviado neste mês.",
            Status = EmAndamento,
        },
    ];

    private static readonly Tarefa[] TarefasDoJuridico =
    [
        new(721, Pessoa.Camila, "2026-12-10", "2026-12-17", "Revisar o contrato da Construtora Vale Norte", 615)
        {
            Descricao = "Conferir quem é o gestor e a multa por rescisão.",
            Status = EmAndamento,
        },
        new(722, Pessoa.Lucas, "2026-12-10", "2026-12-21", "Cadastrar os gestores de contrato no sistema", 615),
        new(723, Pessoa.Paula, "2026-12-16", "2026-12-23", "Contratar a plataforma de assinatura digital", 614)
        {
            Status = EmAndamento,
        },
        new(724, Pessoa.Camila, "2026-12-16", "2027-01-08", "Treinar a equipe em assinatura digital", 614),
        new(725, Pessoa.Lucas, "2026-12-03", "2027-01-15", "Migrar os pareceres de 2026 para a base", 616)
        {
            Status = EmAndamento,
        },
        new(726, Pessoa.Paula, "2026-12-14", "2027-01-29", "Levantar os contratos que vencem em março")
        {
            Status = EmAndamento,
        },
        new(727, Pessoa.Marina, "2026-12-03", "2026-12-15", "Publicar o modelo de parecer", 616)
        {
            Concluida = "2026-12-14 11:30",
        },
    ];

    /// <summary>Quem avalia é sempre a direção da equipe.</summary>
    /// <param name="trechos">Os que podem ser usados como fonte.</param>
    public static IEnumerable<Decisao> Criar(
        IEnumerable<TrechoDocumento> trechos, DatasDoSeed datas)
    {
        var documentos = trechos.ToDictionary(t => t.Id, t => t.DocumentoId);
        return
        [
            .. DeCompras.Select(p => Propor(p, Equipe.Compras, Pessoa.Beatriz)),
            .. DoJuridico.Select(p => Propor(p, Equipe.Juridico, Pessoa.Marina)),
            .. DeProjetos.Select(p => Propor(p, Equipe.Projetos, Pessoa.Andre)),
        ];

        Decisao Propor(Proposta proposta, Guid equipeId, Guid diretorId)
        {
            var decisao = new Decisao(
                equipeId,
                proposta.PropostaPor,
                proposta.Titulo,
                proposta.Contexto,
                proposta.Alternativas,
                proposta.Justificativa,
                proposta.Trechos.Select(De).Select(t => new Evidencia(t, documentos[t])),
                proposta.Consulta is { } consulta ? De(consulta) : null,
                datas.InstanteDe(proposta.Em),
                De(proposta.Numero));
            if (proposta.Aprovada is { } aprovada)
            {
                decisao.Aprovar(diretorId, proposta.Comentario, datas.InstanteDe(aprovada));
            }
            else if (proposta.Rejeitada is { } rejeitada)
            {
                decisao.Rejeitar(diretorId, proposta.Comentario!, datas.InstanteDe(rejeitada));
            }

            return decisao;
        }
    }

    /// <summary>Quem cria é a direção da equipe.</summary>
    public static IEnumerable<Acao> CriarAcoes(DatasDoSeed datas)
    {
        return
        [
            .. TarefasDeCompras.Select(t => Abrir(t, Equipe.Compras, Pessoa.Beatriz)),
            .. TarefasDeProjetos.Select(t => Abrir(t, Equipe.Projetos, Pessoa.Andre)),
            .. TarefasDoJuridico.Select(t => Abrir(t, Equipe.Juridico, Pessoa.Marina)),
        ];

        Acao Abrir(Tarefa tarefa, Guid equipeId, Guid diretorId)
        {
            var criadaEm = datas.Instante(tarefa.CriadaEm, 16);
            var acao = new Acao(
                equipeId,
                tarefa.Decisao is { } decisao ? De(decisao) : null,
                tarefa.Titulo,
                tarefa.Descricao,
                tarefa.Responsavel,
                diretorId,
                datas.Dia(tarefa.Prazo),
                criadaEm,
                De(tarefa.Numero));
            if (tarefa.Concluida is { } concluida)
            {
                acao.MudarStatus(StatusAcao.Concluida, datas.InstanteDe(concluida));
            }
            else
            {
                acao.MudarStatus(tarefa.Status, criadaEm);
            }

            return acao;
        }
    }

    /// <param name="Em">Dia e hora, como em <c>2026-12-14 10:30</c>.</param>
    private sealed record Proposta(int Numero, Guid PropostaPor, string Em, int[] Trechos)
    {
        public required string Titulo { get; init; }

        public required string Contexto { get; init; }

        public string Alternativas { get; init; } = ComoEsta;

        public required string Justificativa { get; init; }

        /// <summary>A pergunta de origem.</summary>
        public int? Consulta { get; init; }

        public string? Aprovada { get; init; }

        public string? Rejeitada { get; init; }

        public string? Comentario { get; init; }
    }

    private sealed record Tarefa(
        int Numero, Guid Responsavel, string CriadaEm, string Prazo, string Titulo, int? Decisao = null)
    {
        public string? Descricao { get; init; }

        public StatusAcao Status { get; init; } = Aberta;

        public string? Concluida { get; init; }
    }
}
