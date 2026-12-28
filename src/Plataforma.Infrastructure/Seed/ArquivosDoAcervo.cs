using System.Text;

namespace Plataforma.Infrastructure.Seed;

/// <summary>Conteúdo fictício do documento que a demonstração indexa de verdade.</summary>
internal static class ArquivosDoAcervo
{
    private const int LetrasPorLinha = 86;
    private const double Margem = 56;
    private const double EntreLinhas = 14;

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

    public static byte[] ManualDeAssinaturaDigital()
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
