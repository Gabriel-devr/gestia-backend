using Plataforma.Infrastructure.Seed;

namespace Plataforma.Tests.Apoio;

/// <summary>PDFs de verdade, com texto fictício.</summary>
public static class PdfDeTeste
{
    private const double Margem = 60;

    /// <summary>Uma linha escrita. O espaço é o que a separa da linha de cima.</summary>
    public sealed record Linha(
        string Texto, double Corpo = 11, bool Negrito = false, double Espaco = 14);

    public static Linha Titulo(string texto) => new(texto, 14, true, 30);

    /// <summary>Primeira linha de um parágrafo, afastada da de cima.</summary>
    public static Linha Paragrafo(string texto) => new(texto, Espaco: 26);

    public static byte[] Criar(params Linha[][] paginas)
    {
        var pdf = new EscritorDePdf();
        foreach (var pagina in paginas)
        {
            pdf.NovaPagina();
            double y = EscritorDePdf.Altura - Margem;
            foreach (var linha in pagina)
            {
                y -= linha.Espaco;
                pdf.Escrever(linha.Texto, Margem, y, linha.Corpo, linha.Negrito);
            }
        }

        return pdf.Gerar();
    }

    /// <summary>Um documento curto de duas páginas, diferente a cada chamada.</summary>
    public static byte[] Curto() => Criar(
        [
            Titulo("1. Prazo de entrega"),
            Paragrafo("Sem prazo definido no pedido, o fornecedor entrega o material em até 15 dias."),
        ],
        [
            Titulo("2. Avaliação"),
            Paragrafo($"O atraso é registrado na avaliação do fornecedor {Guid.NewGuid():N}."),
        ]);
}
