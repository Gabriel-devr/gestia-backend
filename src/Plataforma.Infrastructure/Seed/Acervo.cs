using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;

namespace Plataforma.Infrastructure.Seed;

/// <summary>
/// Documentos fictícios das equipes. Só alguns têm trechos: os demais aparecem na lista, e o assistente não
/// acha nada neles.
/// </summary>
internal static partial class Acervo
{
    private const TipoDocumento Norma = TipoDocumento.Norma;
    private const TipoDocumento Procedimento = TipoDocumento.Procedimento;
    private const TipoDocumento Manual = TipoDocumento.Manual;
    private const TipoDocumento Ata = TipoDocumento.Ata;
    private const TipoDocumento Planilha = TipoDocumento.Planilha;
    private const TipoDocumento Outro = TipoDocumento.Outro;

    private const StatusDocumento Revogado = StatusDocumento.Revogado;

    private const int PaginasPadrao = 12;

    private static readonly Modelo[] DoJuridico =
    [
        new(301, "Manual de Assinatura Digital", Manual, "2026-12-22") { NaFila = true },
        new(302, "Manual do Fornecedor", Manual, "2026-12-18")
        {
            Erro = "O PDF está protegido por senha. Envie uma versão sem senha.",
        },
        new(303, "Política de Compras 2026", Norma, "2026-03-12", 32) { Substitui = 306 },
        new(304, "Procedimento de Gestão de Contratos", Procedimento, "2026-03-10", 18),
        new(305, "Manual de Cláusulas Contratuais", Manual, "2026-02-20", 32),
        new(306, "Política de Compras 2025", Norma, "2025-01-14", 28),
        new(340, "Modelo de Parecer Jurídico", Outro, "2026-08-05"),
        new(341, "Ata da reunião de 03/02", Ata, "2026-02-03") { Status = Revogado },
        new(342, "Manual de Governança de Contratos", Manual, "2024-11-11"),
        new(343, "Norma de Proteção de Dados", Norma, "2024-10-21"),
        new(344, "Procedimento de Notificação Extrajudicial", Procedimento, "2024-10-07"),
        new(345, "Modelo de Termo de Confidencialidade", Outro, "2024-09-16"),
        new(346, "Norma de Assinaturas e Procurações", Norma, "2024-08-28") { Status = Revogado },
        new(347, "Procedimento de Encerramento de Contratos", Procedimento, "2024-08-12"),
        new(348, "Matriz de Riscos Contratuais", Planilha, "2024-07-22"),
        new(349, "Manual de Licitações Privadas", Manual, "2024-06-17"),
        new(350, "Norma de Seguros e Garantias", Norma, "2024-05-20"),
        new(351, "Procedimento de Guarda de Documentos", Procedimento, "2024-04-08"),
        new(352, "Modelo de Contrato de Empreitada", Outro, "2024-03-11"),
    ];

    private static readonly Modelo[] DeCompras =
    [
        new(311, "Política de Compras 2026", Norma, "2026-03-12", 32) { Substitui = 316 },
        new(312, "Procedimento de Gestão de Contratos", Procedimento, "2026-03-10", 18),
        new(313, "Ata da reunião de Compras, novembro", Ata, "2026-11-27", 3),
        new(314, "Ata da reunião de Compras, dezembro", Ata, "2026-12-16")
        {
            Erro = "O arquivo só tem imagens. Envie uma versão com texto.",
        },
        new(315, "Procedimento de Recebimento de Materiais", Procedimento, "2026-04-15", 11),
        new(316, "Política de Compras 2025", Norma, "2025-01-14", 28),
        new(360, "Lista de Fornecedores Homologados", Planilha, "2026-12-04"),
        new(361, "Procedimento de Cotação", Procedimento, "2026-07-08"),
        new(362, "Norma de Alçadas de Aprovação", Norma, "2026-05-25"),
        new(363, "Manual do Comprador", Manual, "2025-06-30"),
        new(364, "Modelo de Pedido de Compra", Outro, "2025-04-22"),
        new(365, "Ata da reunião de Compras, outubro", Ata, "2026-10-30") { Status = Revogado },
    ];

    private static readonly Modelo[] DeProjetos =
    [
        new(321, "Memorial Descritivo da Obra Sul", Outro, "2026-12-11")
        {
            Erro = "O arquivo está corrompido. Envie de novo.",
        },
        new(322, "Lista de Materiais da Obra Sul", Planilha, "2026-12-09", 14),
        new(323, "Procedimento de Medição de Obra", Procedimento, "2026-09-14", 16),
        new(370, "Ata de Compatibilização da Obra Sul", Ata, "2026-12-15"),
        new(371, "Cronograma Revisado da Obra Sul", Planilha, "2026-12-08"),
        new(372, "Relatório de Sondagem do Lote 7", Outro, "2026-12-03"),
        new(373, "Memorial de Cálculo da Obra Norte", Outro, "2026-11-19"),
        new(374, "Ata de Compatibilização da Obra Norte", Ata, "2026-11-06"),
        new(375, "Caderno de Encargos", Manual, "2026-10-13"),
        new(376, "Norma de Nomenclatura de Pranchas", Norma, "2026-08-24"),
        new(377, "Manual de Modelagem BIM", Manual, "2026-07-20"),
        new(378, "Procedimento de Revisão de Projeto", Procedimento, "2026-06-29"),
        new(379, "Lista de Materiais da Obra Norte", Planilha, "2026-06-11"),
        new(380, "Memorial Descritivo da Obra Norte", Outro, "2026-05-28"),
        new(381, "Norma de Segurança em Escavações", Norma, "2026-05-07"),
        new(382, "Procedimento de Aprovação na Prefeitura", Procedimento, "2026-04-16"),
        new(383, "Manual de Impermeabilização", Manual, "2026-03-26"),
        new(384, "Checklist de Entrega de Projeto", Outro, "2026-03-05"),
        new(385, "Norma de Instalações Hidráulicas", Norma, "2026-02-12"),
        new(386, "Norma de Instalações Elétricas", Norma, "2026-02-11"),
        new(387, "Procedimento de Controle do Concreto", Procedimento, "2025-11-24"),
        new(388, "Manual de Fundações", Manual, "2025-10-15"),
        new(389, "Tabela de Traços de Argamassa", Planilha, "2025-09-22"),
        new(390, "Procedimento de Visita Técnica", Procedimento, "2025-08-19"),
        new(391, "Manual de Acessibilidade em Projetos", Manual, "2025-07-07"),
        new(392, "Norma de Desenho Técnico", Norma, "2025-05-26"),
        new(393, "Cronograma Padrão de Obra", Planilha, "2025-04-10"),
        new(394, "Procedimento de As Built", Procedimento, "2025-03-13"),
        new(395, "Manual de Sondagem", Manual, "2025-02-06"),
    ];

    private static readonly Modelo[] DosJardins =
    [
        new(331, "Manual de Poda e Irrigação", Manual, "2026-06-02", 20),
    ];

    public static IEnumerable<Documento> Criar(IEnumerable<Equipe> equipes, DatasDoSeed datas)
    {
        var porId = equipes.ToDictionary(e => e.Id);
        return
        [
            .. DaEquipe(Ids.Equipe.Juridico, Ids.Pessoa.Marina, DoJuridico),
            .. DaEquipe(Ids.Equipe.Compras, Ids.Pessoa.Beatriz, DeCompras),
            .. DaEquipe(Ids.Equipe.Projetos, Ids.Pessoa.Andre, DeProjetos),
            .. DaEquipe(Ids.Equipe.Jardins, Ids.Pessoa.Nelson, DosJardins),
        ];

        IEnumerable<Documento> DaEquipe(Guid equipeId, Guid enviadoPorId, Modelo[] modelos)
        {
            var criados = modelos.ToDictionary(
                m => m.Numero, m => Novo(m, porId[equipeId], enviadoPorId, datas));
            foreach (var modelo in modelos)
            {
                if (modelo.Substitui is { } anterior)
                {
                    criados[modelo.Numero].Substituir(criados[anterior]);
                }
            }

            return criados.Values;
        }
    }

    private static Documento Novo(
        Modelo modelo, Equipe equipe, Guid enviadoPorId, DatasDoSeed datas)
    {
        var id = Ids.De(modelo.Numero);
        var formato = modelo.Tipo is Ata or Planilha ? FormatoDeArquivo.Docx : FormatoDeArquivo.Pdf;
        var arquivo = new ArquivoEnviado(
            NomeDeArquivo(modelo.Titulo) + formato.Extensao,
            formato,
            280_000 + (modelo.Titulo.Length * 41_500),
            // Sai do id, porque não há conteúdo. Nunca bate com o de um arquivo de verdade.
            Convert.ToHexStringLower(SHA256.HashData(id.ToByteArray())));
        var criadoEm = datas.Instante(modelo.Data, 8, 50);
        var documento = new Documento(
            equipe, modelo.Titulo, modelo.Tipo, arquivo, enviadoPorId, criadoEm, id);

        if (modelo.Erro is { } erro)
        {
            documento.RecusarIndexacao(erro);
        }
        else if (!modelo.NaFila)
        {
            documento.ConcluirIndexacao(modelo.Paginas, criadoEm);
        }

        if (modelo.Status == Revogado)
        {
            documento.Revogar();
        }

        return documento;
    }

    /// <summary>"Política de Compras 2026" vira <c>politica-de-compras-2026</c>.</summary>
    private static string NomeDeArquivo(string titulo) =>
        ForaDoNome().Replace(Texto.SemAcentos(titulo), "-").Trim('-');

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex ForaDoNome();

    private sealed record Modelo(
        int Numero, string Titulo, TipoDocumento Tipo, string Data, int Paginas = PaginasPadrao)
    {
        /// <summary>Vigente ou revogado. A versão antiga fica substituída por causa da nova.</summary>
        public StatusDocumento Status { get; init; } = StatusDocumento.Vigente;

        public int? Substitui { get; init; }

        public string? Erro { get; init; }

        /// <summary>Ainda espera a indexação.</summary>
        public bool NaFila { get; init; }
    }
}
