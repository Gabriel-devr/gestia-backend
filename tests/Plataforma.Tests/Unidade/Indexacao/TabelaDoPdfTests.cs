using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Plataforma.Application.Indexacao;
using Plataforma.Domain.Documentos;
using Plataforma.Infrastructure;
using Plataforma.Tests.Apoio;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace Plataforma.Tests.Unidade.Indexacao;

/// <summary>Tabelas, colunas e rodapés de PDF. O texto vai sem acento, que este escritor não aceita.</summary>
public sealed class TabelaDoPdfTests
{
    private static readonly double[] Colunas = [60, 180, 420];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cada_linha_da_tabela_vira_um_paragrafo_com_as_celulas_na_ordem(bool comBordas)
    {
        var texto = await LerAsync(pagina =>
        {
            pagina.Escrever("1.3 Responsabilidades", 60, 760, negrito: true);
            pagina.Escrever("O quadro mostra quem faz cada parte do trabalho da equipe.", 60, 735);
            // Muita tabela só tem os traços de dentro.
            double[] ys = [710, 686, 650, 626];
            foreach (var y in comBordas ? ys : ys[1..^1])
            {
                pagina.Traco(60, y, 420, y);
            }

            foreach (var x in comBordas ? Colunas : Colunas[1..^1])
            {
                pagina.Traco(x, 626, x, 710);
            }

            pagina.Escrever("Quem", 66, 694, negrito: true);
            pagina.Escrever("O que faz", 186, 694, negrito: true);
            pagina.Escrever("Direcao de", 66, 672);
            pagina.Escrever("Compras", 66, 658);
            pagina.Escrever("Aprova compras da sua alcada e", 186, 672);
            pagina.Escrever("mantem esta norma.", 186, 658);
            pagina.Escrever("Juridico", 66, 634);
            pagina.Escrever("Analisa minutas.", 186, 634);
            pagina.Escrever("Na falta de um deles, a decisao sobe para o nivel seguinte.", 60, 600);
        });

        Assert.Equal(
            [
                (true, "1.3 Responsabilidades"),
                (false, "O quadro mostra quem faz cada parte do trabalho da equipe."),
                (false, "Quem | O que faz"),
                (false, "Direcao de Compras | Aprova compras da sua alcada e mantem esta norma."),
                (false, "Juridico | Analisa minutas."),
                (false, "Na falta de um deles, a decisao sobe para o nivel seguinte."),
            ],
            texto);
    }

    [Fact]
    public async Task Celula_que_ocupa_varias_linhas_se_repete_e_a_vazia_guarda_o_lugar()
    {
        var texto = await LerAsync(pagina =>
        {
            // Bordas como retângulos finos e pintados, como fazem os navegadores.
            foreach (var y in new[] { 700, 676, 652, 628 })
            {
                pagina.Pintado(y == 652 ? 180 : 60, y, y == 652 ? 240 : 360);
            }

            foreach (var x in new[] { 60, 180, 300, 420 })
            {
                pagina.PintadoEmPe(x, 628, 72);
            }

            pagina.Escrever("Grupo", 66, 684);
            pagina.Escrever("Item", 186, 684);
            pagina.Escrever("Prazo", 306, 684);
            pagina.Escrever("Obra", 66, 648);
            pagina.Escrever("Cimento", 186, 660);
            pagina.Escrever("5 dias", 306, 660);
            pagina.Escrever("Areia", 186, 636);
        });

        Assert.Equal(
            ["Grupo | Item | Prazo", "Obra | Cimento | 5 dias", "Obra | Areia | -"],
            texto.Select(t => t.Texto));
    }

    /// <summary>Com uma moldura em volta das colunas, cada uma continua sendo lida até o fim.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Texto_em_duas_colunas_e_lido_uma_coluna_por_vez(bool comMoldura)
    {
        var texto = await LerAsync(pagina =>
        {
            for (var i = 0; i < 28; i++)
            {
                pagina.Escrever($"esquerda {i:D2} trata do prazo de entrega", 60, 760 - (i * 14));
                pagina.Escrever($"direita {i:D2} trata da multa por atraso", 320, 760 - (i * 14));
            }

            if (comMoldura)
            {
                pagina.Retangulo(50, 370, 500, 410);
                pagina.Traco(305, 370, 305, 780);
            }
        });

        var tudo = string.Join(' ', texto.Select(t => t.Texto));
        Assert.DoesNotContain("|", tudo);
        Assert.Equal(
            Enumerable.Range(0, 28).Select(i => $"esquerda {i:D2}")
                .Concat(Enumerable.Range(0, 28).Select(i => $"direita {i:D2}")),
            System.Text.RegularExpressions.Regex.Matches(tudo, @"(esquerda|direita) \d\d")
                .Select(m => m.Value));
    }

    [Fact]
    public async Task Moldura_e_sublinhado_nao_sao_tabela()
    {
        var texto = await LerAsync(pagina =>
        {
            pagina.Retangulo(50, 640, 400, 100);
            pagina.Escrever("Aviso importante sobre o canteiro.", 60, 700);
            pagina.Traco(60, 698, 230, 698);
            pagina.Escrever("Fora do quadro.", 60, 600);
        });

        Assert.Equal(
            ["Aviso importante sobre o canteiro.", "Fora do quadro."], texto.Select(t => t.Texto));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(5, false)]
    public async Task Rodape_e_cabecalho_repetidos_saem_se_ha_paginas_para_saber(int paginas, bool ficam)
    {
        var texto = await LerAsync([.. Enumerable.Range(1, paginas).Select(n => (Action<Pagina>)(pagina =>
        {
            pagina.Escrever("Norma de compras", 60, 800);
            pagina.Escrever($"Etapa {n}", 60, 760);
            // Repete-se, mas no meio da página.
            pagina.Escrever("Assinatura do responsavel", 60, 400);
            pagina.Escrever($"Uso interno - Pagina {n} de {paginas}", 60, 30);
        }))]);

        string[] daPagina = ficam
            ? ["Norma de compras", "Etapa #", "Assinatura do responsavel", $"Uso interno - Pagina # de {paginas}"]
            : ["Etapa #", "Assinatura do responsavel"];
        // A primeira página fica inteira: o cabeçalho pode ter um dado que não está em outro lugar.
        string[] daPrimeira =
            ["Norma de compras", "Etapa 1", "Assinatura do responsavel", $"Uso interno - Pagina 1 de {paginas}"];
        Assert.Equal(
            daPrimeira.Concat(Enumerable.Range(2, paginas - 1)
                .SelectMany(n => daPagina.Select(t => t.Replace("#", $"{n}")))),
            texto.Select(t => t.Texto));
    }

    [Fact]
    public async Task Texto_da_margem_que_aparece_em_poucas_paginas_fica()
    {
        var poucas = await LerAsync([.. Enumerable.Range(1, 6).Select(n => (Action<Pagina>)(pagina =>
        {
            pagina.Escrever($"Conteudo da folha {n}", 60, 500);
            if (n <= 3)
            {
                pagina.Escrever("Valido para obras", 60, 30);
            }
        }))]);
        Assert.Equal(3, poucas.Count(t => t.Texto == "Valido para obras"));
    }

    /// <summary>Uma data parece "página 1 de 2026", e avança junto com as páginas.</summary>
    [Fact]
    public async Task So_sai_o_numero_que_conta_as_paginas_do_arquivo()
    {
        var texto = await LerAsync([.. Enumerable.Range(1, 4).Select(n => (Action<Pagina>)(pagina =>
        {
            pagina.Escrever($"Medicao {n:D2}/2026", 60, 800);
            pagina.Escrever($"{n:D2}/2026", 400, 760);
            pagina.Escrever($"Texto {n}", 60, 500);
            // A capa não conta.
            pagina.Escrever(n == 1 ? "Capa" : $"Obra {n - 1}/3", 60, 60);
            pagina.Escrever($"{n}/4", 400, 30);
        }))]);

        var tudo = texto.ConvertAll(t => t.Texto);
        foreach (var n in Enumerable.Range(1, 4))
        {
            Assert.Contains($"Medicao {n:D2}/2026", tudo);
            Assert.Contains($"{n:D2}/2026", tudo);
            Assert.DoesNotContain($"{n}/4", tudo);
        }

        Assert.Equal(["Obra 1/3"], tudo.Where(t => t.StartsWith("Obra", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Linha_de_tabela_repetida_na_margem_fica()
    {
        var texto = await LerAsync([.. Enumerable.Repeat<Action<Pagina>>(pagina =>
        {
            foreach (var y in new[] { 780, 800, 820 })
            {
                pagina.Traco(60, y, 420, y);
            }

            foreach (var x in Colunas)
            {
                pagina.Traco(x, 780, x, 820);
            }

            pagina.Escrever("Item", 66, 806);
            pagina.Escrever("Prazo", 186, 806);
            pagina.Escrever("Cimento", 66, 786);
            pagina.Escrever("5 dias", 186, 786);
        }, 3)]);

        Assert.Equal(
            Enumerable.Repeat<string[]>(["Item | Prazo", "Cimento | 5 dias"], 3).SelectMany(l => l),
            texto.Select(t => t.Texto));
    }

    private static async Task<List<(bool EhTitulo, string Texto)>> LerAsync(
        params Action<Pagina>[] paginas)
    {
        var pdf = new PdfDocumentBuilder();
        var normal = pdf.AddStandard14Font(Standard14Font.Helvetica);
        var negrito = pdf.AddStandard14Font(Standard14Font.HelveticaBold);
        foreach (var desenhar in paginas)
        {
            desenhar(new Pagina(pdf.AddPage(PageSize.A4), normal, negrito));
        }

        await using var servicos = new ServiceCollection()
            .AddInfrastructure(new ConfigurationBuilder().Build())
            .AddLogging()
            .BuildServiceProvider();
        var texto = await servicos.GetRequiredService<IExtratorDeTexto>().ExtrairAsync(
            FormatoDeArquivo.Pdf, new MemoryStream(pdf.Build()), TestContext.Current.CancellationToken);
        return [.. texto.Paragrafos.Select(p => (p.EhTitulo, p.Texto))];
    }

    private sealed class Pagina(
        PdfPageBuilder pagina, PdfDocumentBuilder.AddedFont normal, PdfDocumentBuilder.AddedFont forte)
    {
        public void Escrever(string texto, double x, double y, bool negrito = false) =>
            pagina.AddText(texto, 11, new PdfPoint(x, y), negrito ? forte : normal);

        public void Traco(double x1, double y1, double x2, double y2) =>
            pagina.DrawLine(new PdfPoint(x1, y1), new PdfPoint(x2, y2));

        public void Retangulo(double x, double y, double largura, double altura) =>
            pagina.DrawRectangle(new PdfPoint(x, y), largura, altura);

        public void Pintado(double x, double y, double largura) =>
            pagina.DrawRectangle(new PdfPoint(x, y), largura, 0.75, lineWidth: 0.01, fill: true);

        public void PintadoEmPe(double x, double y, double altura) =>
            pagina.DrawRectangle(new PdfPoint(x, y), 0.75, altura, lineWidth: 0.01, fill: true);
    }
}
