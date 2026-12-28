using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Plataforma.Domain.Documentos;

namespace Plataforma.Infrastructure.Seed;

/// <summary>Arquivos fictícios dos documentos da demonstração.</summary>
internal static class ArquivosDoAcervo
{
    private const int LetrasPorLinha = 86;
    private const double Margem = 56;
    private const double EntreLinhas = 14;
    private const string Aviso = "Documento fictício, só com os trechos usados na demonstração.";

    private static readonly (string Titulo, string[] Paragrafos)[][] ManualDeAssinatura =
    [
        [
            ("1. Quando usar", [
                "Contratos, aditivos, termos de confidencialidade e procurações da empresa são assinados por meio digital. O papel fica para os casos em que a outra parte ou um cartório o exige.",
                "Atas de reunião e comunicados internos não precisam de assinatura digital. Basta o registro no sistema da equipe.",
            ]),
            ("2. Tipos de assinatura", [
                "A assinatura qualificada usa certificado digital e é obrigatória em contratos acima de R$ 100.000,00 e em procurações.",
                "A assinatura avançada, confirmada por código enviado ao celular, vale para os demais contratos e para os aditivos de prazo.",
            ]),
        ],
        [
            ("3. Certificado digital", [
                "O certificado é pessoal. Quem assina guarda a senha e não a empresta, nem para um substituto durante as férias.",
                "A validade do certificado é de um ano. O pedido de renovação é aberto com 30 dias de antecedência, no sistema de contratos.",
                "Em caso de perda ou suspeita de uso indevido, o titular pede a revogação no mesmo dia e avisa a direção do Jurídico.",
            ]),
            ("4. Como assinar", [
                "O responsável confere a versão final do documento, inclui as partes na ordem de assinatura e envia o convite. Cada parte tem 10 dias úteis para assinar.",
                "Vencido o prazo, o convite é cancelado e um novo só é enviado depois de confirmar o interesse da outra parte.",
            ]),
            ("5. Guarda", [
                "O arquivo assinado e o relatório de assinaturas ficam na pasta do contrato por 10 anos, contados do fim da vigência.",
            ]),
        ],
    ];

    /// <summary>
    /// O arquivo do documento, com cada trecho na página que as citações informam. O que espera a indexação
    /// tem o texto completo.
    /// </summary>
    public static byte[] Criar(Domain.Documentos.Documento documento, IReadOnlyList<TrechoDocumento> trechos)
    {
        if (documento.StatusIndexacao == StatusIndexacao.Pendente)
        {
            return ManualDeAssinaturaDigital();
        }

        var paginas = Enumerable.Range(1, documento.TotalPaginas ?? 1)
            .Select(p => trechos.Where(t => t.Pagina == p).ToList()).ToList();
        return documento.MimeType == FormatoDeArquivo.Pdf.MimeType
            ? CriarPdf(documento.Titulo, paginas)
            : CriarDocx(documento.Titulo, paginas);
    }

    private static byte[] CriarPdf(string titulo, List<List<TrechoDocumento>> paginas)
    {
        var pdf = new EscritorDePdf();
        for (var i = 0; i < paginas.Count; i++)
        {
            pdf.NovaPagina();
            pdf.Escrever($"{titulo} · Página {i + 1} de {paginas.Count}", Margem, Margem / 2, corpo: 9);
            var y = EscritorDePdf.Altura - Margem;
            if (i == 0)
            {
                pdf.Escrever(titulo, Margem, y, corpo: 18, negrito: true);
                y -= 2 * EntreLinhas;
                pdf.Escrever(Aviso, Margem, y);
            }

            foreach (var trecho in paginas[i])
            {
                y -= trecho.EhTitulo ? 2 * EntreLinhas : EntreLinhas / 2;
                foreach (var linha in Quebrar(trecho.Conteudo))
                {
                    y -= EntreLinhas;
                    pdf.Escrever(linha, Margem, y, trecho.EhTitulo ? 13 : 11, trecho.EhTitulo);
                }
            }
        }

        return pdf.Gerar();
    }

    private static byte[] CriarDocx(string titulo, List<List<TrechoDocumento>> paginas)
    {
        using var saida = new MemoryStream();
        using (var docx = WordprocessingDocument.Create(saida, WordprocessingDocumentType.Document))
        {
            var corpo = new Body(Paragrafo(titulo, negrito: true), Paragrafo(Aviso));
            for (var i = 0; i < paginas.Count; i++)
            {
                if (i > 0)
                {
                    corpo.Append(new Paragraph(new Run(new Break { Type = BreakValues.Page })));
                }

                corpo.Append(paginas[i].Select(t => Paragrafo(t.Conteudo, t.EhTitulo)));
            }

            docx.AddMainDocumentPart().Document = new Document(corpo);
        }

        return saida.ToArray();

        static Paragraph Paragrafo(string texto, bool negrito = false) => new(
            negrito ? new Run(new RunProperties(new Bold()), new Text(texto)) : new Run(new Text(texto)));
    }

    private static byte[] ManualDeAssinaturaDigital()
    {
        var pdf = new EscritorDePdf();
        for (var i = 0; i < ManualDeAssinatura.Length; i++)
        {
            pdf.NovaPagina();
            var y = EscritorDePdf.Altura - Margem;
            if (i == 0)
            {
                pdf.Escrever("Manual de Assinatura Digital", Margem, y, corpo: 18, negrito: true);
                y -= 2 * EntreLinhas;
            }

            foreach (var (titulo, paragrafos) in ManualDeAssinatura[i])
            {
                y -= 2 * EntreLinhas;
                pdf.Escrever(titulo, Margem, y, corpo: 13, negrito: true);
                foreach (var paragrafo in paragrafos)
                {
                    y -= EntreLinhas / 2;
                    foreach (var linha in Quebrar(paragrafo))
                    {
                        y -= EntreLinhas;
                        pdf.Escrever(linha, Margem, y);
                    }
                }
            }
        }

        return pdf.Gerar();
    }

    private static List<string> Quebrar(string paragrafo)
    {
        var linhas = new List<string>();
        var linha = new StringBuilder();
        foreach (var palavra in paragrafo.Split(' '))
        {
            if (linha.Length + palavra.Length >= LetrasPorLinha)
            {
                linhas.Add(linha.ToString());
                linha.Clear();
            }

            linha.Append(linha.Length > 0 ? " " : "").Append(palavra);
        }

        linhas.Add(linha.ToString());
        return linhas;
    }
}
