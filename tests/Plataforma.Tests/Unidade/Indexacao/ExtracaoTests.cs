using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Plataforma.Application.Indexacao;
using Plataforma.Domain.Documentos;
using Plataforma.Infrastructure;
using Plataforma.Infrastructure.Indexacao;
using Plataforma.Tests.Apoio;
using static Plataforma.Tests.Apoio.DocxDeTeste;

namespace Plataforma.Tests.Unidade.Indexacao;

/// <summary>Leitura de PDFs e DOCX de verdade, e os limites dela.</summary>
public sealed class ExtracaoTests
{
    private const string Ilegivel = "Não foi possível extrair o texto do arquivo.";
    private const string Grande =
        "O arquivo é grande demais para ser indexado. Divida-o em partes menores.";
    private const string Demorado =
        "O arquivo demorou demais para ser lido. Envie uma versão mais simples.";

    /// <summary>O caminho que o Word grava até o texto de uma caixa.</summary>
    private const string Caixa =
        """<w:drawing><wp:inline xmlns:wp="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing"><a:graphic xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"><a:graphicData uri="x"><wps:wsp xmlns:wps="http://schemas.microsoft.com/office/word/2010/wordprocessingShape"><wps:txbx><w:txbxContent>""";

    private const string FimDaCaixa =
        "</w:txbxContent></wps:txbx></wps:wsp></a:graphicData></a:graphic></wp:inline></w:drawing>";

    private readonly LogEmMemoria _log = new();

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Pdf_com_senha_e_recusado_com_o_motivo()
    {
        // A conferência não bate com senha nenhuma, nem com a vazia.
        var senha = new string('A', 64);
        var pdf = Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(PdfDeTeste.Curto()).Replace(
            "/Root 1 0 R",
            "/Root 1 0 R /ID [<41414141><41414141>] /Encrypt << /Filter /Standard /V 1 /R 2 "
                + $"/P -4 /O <{senha}> /U <{senha}> >>"));

        Assert.Equal(
            "O PDF está protegido por senha. Envie uma versão sem senha.",
            await RecusarAsync(FormatoDeArquivo.Pdf, pdf));
    }

    [Fact]
    public async Task Pdf_vira_paragrafos_com_pagina_e_titulo()
    {
        var pdf = PdfDeTeste.Criar(
            [
                PdfDeTeste.Titulo("Política de Compras"),
                new("4.3 Aditivos contratuais.", 11, true, 26),
                PdfDeTeste.Paragrafo(
                    "Aditivos com valor superior a R$ 50.000,00 serão submetidos ao Jurídico, que terá"),
                new("até 5 (cinco) dias úteis para emitir parecer. O gestor deve enviá-"),
                new("lo ao fornecedor e responder às dú-"),
                new("vidas."),
                new("Este parágrafo começa sem espaço a mais, depois de uma linha curta."),
                new("Página 1 de 2", 9, Espaco: 500),
            ],
            [PdfDeTeste.Paragrafo("À noite, não há expediente: “exceto” em urgência.")]);

        var texto = await ExtrairAsync(FormatoDeArquivo.Pdf, pdf);

        Assert.Equal(2, texto.TotalPaginas);
        Assert.Equal(
            [
                (1, true, "Política de Compras"),
                (1, true, "4.3 Aditivos contratuais."),
                (1, false,
                    "Aditivos com valor superior a R$ 50.000,00 serão submetidos ao Jurídico, que terá até "
                        + "5 (cinco) dias úteis para emitir parecer. O gestor deve enviá-lo ao fornecedor e "
                        + "responder às dúvidas."),
                (1, false, "Este parágrafo começa sem espaço a mais, depois de uma linha curta."),
                (2, false, "À noite, não há expediente: “exceto” em urgência."),
            ],
            texto.Paragrafos.Select(p => (p.Pagina, p.EhTitulo, p.Texto)));
    }

    [Fact]
    public async Task Docx_vira_paragrafos_com_titulo_de_estilo_tabela_por_linha_e_paginas_do_word()
    {
        const string marca = "<w:r><w:lastRenderedPageBreak/></w:r>";
        var docx = Criar(
            Titulo("Recebimento")
            + Paragrafo("Recebimento 3", """<w:pStyle w:val="Sumrio1"/>""")
            + """
              <w:p><w:r><w:t>O prazo</w:t></w:r><w:r><w:t xml:space="preserve"> </w:t></w:r>
              <w:r><w:rPr><w:b/></w:rPr><w:t>é de 15 dias</w:t></w:r><w:del><w:r><w:delText>30</w:delText></w:r></w:del>
              <w:moveFrom><w:r><w:t>levado</w:t></w:r></w:moveFrom><w:r><w:t>.</w:t></w:r></w:p>
              """
            + """<w:p><w:r><w:br w:type="page"/></w:r></w:p>"""
            + $"<w:p>{marca}<w:r><w:rPr><w:b/></w:rPr><w:t>Conferência</w:t></w:r></w:p>"
            + $"""
              <w:tbl><w:tr><w:tc>{Paragrafo("Item")}</w:tc><w:tc>{Paragrafo("Prazo")}</w:tc></w:tr>
              <w:tr><w:tc>{Paragrafo("Cimento")}</w:tc><w:tc>{Paragrafo("")}{Paragrafo("5 dias")}</w:tc></w:tr></w:tbl>
              """
            + $"""
              <w:p><w:r><mc:AlternateContent><mc:Choice Requires="wps">{Caixa}{Paragrafo("Na caixa")}{FimDaCaixa}</mc:Choice>
              <mc:Fallback><w:pict><v:shape xmlns:v="urn:schemas-microsoft-com:vml"><v:textbox><w:txbxContent>{Paragrafo("Na caixa")}</w:txbxContent></v:textbox></v:shape></w:pict></mc:Fallback></mc:AlternateContent></w:r>
              <w:r><w:t>Fora da caixa</w:t></w:r></w:p>
              """
            + $"<w:p>{marca}<w:r><w:t>Fim</w:t></w:r></w:p>"
            + Paragrafo("Regra da casa", """<w:pStyle w:val="DaCasa"/>""")
            + Paragrafo("Estilo sem saída", """<w:pStyle w:val="Volta"/>"""));

        var texto = await ExtrairAsync(FormatoDeArquivo.Docx, docx);

        Assert.Equal(3, texto.TotalPaginas);
        Assert.Equal(
            [
                (1, true, "Recebimento"),
                (1, false, "O prazo é de 15 dias."),
                (2, true, "Conferência"),
                (2, false, "Item | Prazo"),
                (2, false, "Cimento | 5 dias"),
                (2, false, "Na caixa"),
                (2, false, "Fora da caixa"),
                (3, false, "Fim"),
                (3, true, "Regra da casa"),
                (3, false, "Estilo sem saída"),
            ],
            texto.Paragrafos.Select(p => (p.Pagina, p.EhTitulo, p.Texto)));
    }

    /// <summary>O Word também grava no formato estrito, com outros endereços no XML.</summary>
    [Fact]
    public async Task Docx_estrito_e_lido_igual()
    {
        var docx = Empacotar(
            """<w:document xmlns:w="http://purl.oclc.org/ooxml/wordprocessingml/main"><w:body><w:p><w:pPr><w:pStyle w:val="Ttulo1"/></w:pPr><w:r><w:t>Prazo</w:t></w:r></w:p></w:body></w:document>""");

        var paragrafo = Assert.Single((await ExtrairAsync(FormatoDeArquivo.Docx, docx)).Paragrafos);

        Assert.Equal((true, "Prazo"), (paragrafo.EhTitulo, paragrafo.Texto));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("""<w:p><w:r><w:br w:type="page"/></w:r></w:p>""", 2)]
    public async Task Docx_sem_marcas_do_word_usa_as_quebras_feitas_a_mao_ou_uma_pagina(
        string quebra, int pagina)
    {
        var texto = await ExtrairAsync(
            FormatoDeArquivo.Docx, Criar(Paragrafo("Antes") + quebra + Paragrafo("Depois")));

        Assert.Equal(pagina, texto.TotalPaginas);
        Assert.Equal([1, pagina], texto.Paragrafos.Select(p => p.Pagina));
    }

    [Fact]
    public async Task Sem_texto_nao_ha_paragrafos()
    {
        Assert.Empty((await ExtrairAsync(FormatoDeArquivo.Pdf, PdfDeTeste.Criar([]))).Paragrafos);
        Assert.Empty((await ExtrairAsync(FormatoDeArquivo.Docx, Criar(Paragrafo(" ")))).Paragrafos);
    }

    public static TheoryData<string, FormatoDeArquivo, byte[]> Ilegiveis => new()
    {
        { "pdf corrompido", FormatoDeArquivo.Pdf, ArquivoDeTeste.NovoPdf().Conteudo },
        { "pdf cortado", FormatoDeArquivo.Pdf, PdfDeTeste.Curto()[..40] },
        { "docx sem o pacote", FormatoDeArquivo.Docx, ArquivoDeTeste.NovoDocx().Conteudo },
        { "docx cortado", FormatoDeArquivo.Docx, Criar(Paragrafo("x"))[..200] },
        { "xml quebrado", FormatoDeArquivo.Docx, Empacotar("<w:document><w:body>") },
        {
            "entidade externa", FormatoDeArquivo.Docx,
            Empacotar("""<!DOCTYPE x [<!ENTITY e SYSTEM "file:///etc/hostname">]><x>&e;</x>""")
        },
        {
            "xml fundo demais", FormatoDeArquivo.Docx,
            Criar(string.Concat(Enumerable.Repeat("<w:sdt><w:sdtContent>", 400)))
        },
    };

    [Theory]
    [MemberData(nameof(Ilegiveis), DisableDiscoveryEnumeration = true)]
    public async Task Arquivo_que_nao_abre_e_recusado(
        string caso, FormatoDeArquivo formato, byte[] conteudo)
    {
        Assert.True(await RecusarAsync(formato, conteudo) == Ilegivel, caso);
    }

    [Fact]
    public async Task Docx_que_cresce_alem_do_limite_para_no_meio()
    {
        var zeros = new byte[1024 * 1024];
        var bomba = Empacotar("<x/>", ("word/media/fundo.bin", saida =>
        {
            for (var i = 0; i < 101; i++)
            {
                saida.Write(zeros);
            }
        }
        ));
        Assert.True(bomba.Length < 2 * 1024 * 1024, "No envio, ele parece pequeno.");

        Assert.Equal(Grande, await RecusarAsync(FormatoDeArquivo.Docx, bomba));
    }

    [Fact]
    public async Task Docx_com_um_texto_ou_uma_tag_enorme_para_antes_de_abrir()
    {
        var enorme = new string('a', 9 * 1024 * 1024);

        Assert.Equal(
            Grande, await RecusarAsync(FormatoDeArquivo.Docx, Criar(Paragrafo(enorme))));
        Assert.Equal(
            Grande,
            await RecusarAsync(FormatoDeArquivo.Docx, Criar($"""<w:p w:x="{enorme}"/>""")));
    }

    /// <summary>O leitor junta estas seções inteiras, e dentro delas "&lt;" não abre tag.</summary>
    [Theory]
    [InlineData("<![CDATA[", "]]>")]
    [InlineData("<!--", "-->")]
    [InlineData("<?x ", "?>")]
    public async Task Docx_com_uma_secao_cheia_de_sinais_de_tag_para_antes_de_abrir(
        string abre, string fecha)
    {
        // Em cada volta o sinal cai em outro ponto, inclusive dividido entre dois blocos de leitura.
        for (var i = 0; i < 12; i++)
        {
            var antes = new string('a', (64 * 1024) - 220 + (i * 20));
            var cheio = Criar(
                Paragrafo(antes) + $"<w:p><w:r><w:t>{abre}{new string('<', 1024 * 1024)}{fecha}</w:t></w:r></w:p>");

            Assert.Equal(Grande, await RecusarAsync(FormatoDeArquivo.Docx, cheio));
        }
    }

    [Fact]
    public async Task Docx_com_varias_secoes_no_mesmo_texto_soma_todas()
    {
        var secao = $"<![CDATA[{new string('<', 300_000)}]]>";

        Assert.Equal(
            Grande,
            await RecusarAsync(
                FormatoDeArquivo.Docx,
                Criar($"<w:p><w:r><w:t>{secao}{secao}{secao}{secao}</w:t></w:r></w:p>")));
    }

    [Fact]
    public async Task Docx_com_secoes_pequenas_e_lido()
    {
        var texto = await ExtrairAsync(
            FormatoDeArquivo.Docx,
            Criar("<!-- <a> --><w:p><w:r><w:t><![CDATA[Prazo <de> 5]] dias]]></w:t></w:r></w:p><?x <?>"));

        Assert.Equal("Prazo <de> 5]] dias", Assert.Single(texto.Paragrafos).Texto);
    }

    [Theory]
    [InlineData("word/styles.xml", 4)]
    [InlineData("word/_rels/outro.xml.rels", 4)]
    public async Task Docx_com_estilos_ou_vinculos_grandes_demais_e_recusado(string parte, int megabytes)
    {
        var item = $"<a b=\"{new string('x', 1_000)}\"/>";
        var enchimento = string.Concat(Enumerable.Repeat(item, megabytes * 1024 * 1024 / item.Length + 1));

        Assert.Equal(Grande, await RecusarAsync(FormatoDeArquivo.Docx, ComParte(parte, enchimento)));
    }

    [Theory]
    [InlineData(4_000, true)]
    [InlineData(5_001, false)]
    public async Task Docx_tem_maximo_de_estilos(int quantos, bool passa)
    {
        var docx = ComParte("word/styles.xml", string.Concat(Enumerable.Range(0, quantos).Select(
            i => $"""<w:style w:styleId="e{i}"><w:name w:val="heading 1"/></w:style>""")));

        if (passa)
        {
            Assert.Single((await ExtrairAsync(FormatoDeArquivo.Docx, docx)).Paragrafos);
        }
        else
        {
            Assert.Equal(Grande, await RecusarAsync(FormatoDeArquivo.Docx, docx));
        }
    }

    [Fact]
    public async Task Docx_com_nomes_de_tag_sem_fim_e_recusado()
    {
        var corpo = string.Concat(Enumerable.Range(0, 10_001).Select(i => $"<t{i}/>"));

        Assert.Equal(Grande, await RecusarAsync(FormatoDeArquivo.Docx, Criar(corpo)));
    }

    [Fact]
    public async Task Docx_com_nomes_compridos_demais_e_recusado()
    {
        // Poucos nomes, e nenhuma tag grande, mas juntos eles passam de 1 milhão de caracteres.
        var corpo = string.Concat(Enumerable.Range(0, 11).Select(i => $"<t{i}{new string('n', 100_000)}/>"));

        Assert.Equal(Grande, await RecusarAsync(FormatoDeArquivo.Docx, Criar(corpo)));
    }

    [Fact]
    public async Task Docx_com_celulas_vazias_sem_fim_e_recusado()
    {
        var linha = $"<w:tbl><w:tr><w:tc>{Paragrafo("x")}</w:tc>{Repetir("<w:tc/>", 100)}</w:tr></w:tbl>";
        var texto = await ExtrairAsync(FormatoDeArquivo.Docx, Criar(linha), ("Caracteres", "405"));
        Assert.Equal("x" + Repetir(" | -", 100), Assert.Single(texto.Paragrafos).Texto);

        Assert.Equal(
            Grande, await RecusarAsync(FormatoDeArquivo.Docx, Criar(linha), ("Caracteres", "404")));

        static string Repetir(string texto, int vezes) => string.Concat(Enumerable.Repeat(texto, vezes));
    }

    /// <summary>Outros programas guardam os próprios dados no arquivo, e o leitor não chega a abri-los.</summary>
    [Fact]
    public async Task Problema_em_parte_que_nao_e_lida_nao_recusa_o_docx()
    {
        (string, Action<Stream>)[] extras =
        [
            ("word/_rels/document.xml.rels", s => s.Write(Encoding.UTF8.GetBytes(
                """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="a" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/customXml" Target="../customXml/item1.xml"/>
                  <Relationship Id="b" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/customXml" Target="../customXml/item2.xml"/>
                </Relationships>
                """))),
            ("customXml/item1.xml", s => s.Write(
                [0xFF, 0xFE, .. Encoding.Unicode.GetBytes("""<?xml version="1.0" encoding="utf-16"?><a/>""")])),
            // Nem é XML: abrir falharia.
            ("customXml/item2.xml", s => s.Write(new byte[2 * 1024 * 1024])),
        ];

        var texto = await ExtrairAsync(
            FormatoDeArquivo.Docx, Empacotar(DocumentoDe(Paragrafo("Prazo")), extras));

        Assert.Equal("Prazo", Assert.Single(texto.Paragrafos).Texto);
        // No que é lido, a mesma codificação continua recusada.
        Assert.Equal(
            Ilegivel,
            await RecusarAsync(
                FormatoDeArquivo.Docx,
                Empacotar(
                    DocumentoDe(Paragrafo("Prazo")),
                    ("word/styles.xml", s => s.Write(Encoding.Unicode.GetBytes("<a/>"))))));
    }

    [Fact]
    public async Task Tabela_do_docx_junta_os_paragrafos_da_celula_e_guarda_o_lugar_da_vazia()
    {
        var dentro = $"<w:tbl><w:tr><w:tc>{Paragrafo("a")}</w:tc><w:tc>{Paragrafo("b")}</w:tc></w:tr></w:tbl>";
        var docx = Criar(
            $"""
            <w:tbl><w:tr><w:tc>{Titulo("Quem")}</w:tc><w:tc>{Titulo("Prazo")}</w:tc><w:tc>{Titulo("Nota")}</w:tc></w:tr>
            <w:tr><w:tc>{Paragrafo("Direção de")}{Paragrafo("Compras")}</w:tc><w:tc>{Paragrafo("")}</w:tc><w:tc>{Paragrafo("Aprova")}{dentro}{Paragrafo("")}</w:tc></w:tr>
            <w:tr><w:tc>{Paragrafo("")}</w:tc><w:tc>{Paragrafo("")}</w:tc></w:tr></w:tbl>
            """);

        var texto = await ExtrairAsync(FormatoDeArquivo.Docx, docx);

        Assert.Equal(
            [(false, "Quem | Prazo | Nota"), (false, "Direção de Compras | - | Aprova a / b")],
            texto.Paragrafos.Select(p => (p.EhTitulo, p.Texto)));
    }

    [Theory]
    [InlineData("PartesDoDocx", 5, true)]
    [InlineData("PartesDoDocx", 4, false)]
    [InlineData("Paragrafos", 2, true)]
    [InlineData("Paragrafos", 1, false)]
    [InlineData("Caracteres", 11, true)]
    [InlineData("Caracteres", 10, false)]
    public async Task Limites_do_docx_valem_ate_o_ultimo(string limite, int valor, bool passa)
    {
        await ConferirLimiteAsync(
            FormatoDeArquivo.Docx, Criar(Paragrafo("Antes") + Paragrafo("Depois")), limite, valor, passa);
    }

    [Theory]
    [InlineData("PaginasDoPdf", 2, true)]
    [InlineData("PaginasDoPdf", 1, false)]
    [InlineData("Paragrafos", 2, true)]
    [InlineData("Paragrafos", 1, false)]
    [InlineData("Caracteres", 11, true)]
    [InlineData("Caracteres", 10, false)]
    public async Task Limites_do_pdf_valem_ate_o_ultimo(string limite, int valor, bool passa)
    {
        await ConferirLimiteAsync(
            FormatoDeArquivo.Pdf,
            PdfDeTeste.Criar([new("Antes")], [new("Depois")]), limite, valor, passa);
    }

    /// <summary>Um ZIP pode dizer que tem menos partes do que tem.</summary>
    [Fact]
    public async Task Docx_com_a_conta_de_partes_errada_e_recusado()
    {
        var docx = Criar(Paragrafo("x"));
        var fim = docx.AsSpan().LastIndexOf("PK\x05\x06"u8);
        docx[fim + 10] = 1;

        Assert.Equal(Ilegivel, await RecusarAsync(FormatoDeArquivo.Docx, docx));
    }

    [Fact]
    public async Task Leitura_travada_e_abandonada_no_prazo()
    {
        using var solta = new ManualResetEventSlim();
        var arquivo = new MemoryStream([1]);
        await using var servicos = Servicos(
            [("TempoDeExtracao", "00:00:00.050")],
            new LeitorTravado(solta));

        var erro = await Assert.ThrowsAsync<ArquivoRecusadoException>(() => servicos
            .GetRequiredService<IExtratorDeTexto>()
            .ExtrairAsync(FormatoDeArquivo.Pdf, arquivo, Cancelamento));

        Assert.Equal(Demorado, erro.Message);
        Assert.Contains("A leitura do arquivo passou de 00:00:00.0500000 e foi abandonada.", _log.Linhas);
        // O arquivo continua com ela até o fim, e só então é fechado.
        Assert.True(arquivo.CanRead);
        solta.Set();
        SpinWait.SpinUntil(() => !arquivo.CanRead, TimeSpan.FromSeconds(10));
        Assert.False(arquivo.CanRead);
    }

    [Fact]
    public async Task Cancelar_nao_e_recusar_o_arquivo()
    {
        using var solta = new ManualResetEventSlim();
        await using var servicos = Servicos([], new LeitorTravado(solta));
        using var parada = new CancellationTokenSource();
        var extracao = servicos.GetRequiredService<IExtratorDeTexto>()
            .ExtrairAsync(FormatoDeArquivo.Pdf, new MemoryStream([1]), parada.Token);

        await parada.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => extracao);
        solta.Set();
    }

    private static byte[] ComParte(string nome, string corpo) => Empacotar(
        DocumentoDe(Paragrafo("x")),
        (nome, s => s.Write(Encoding.UTF8.GetBytes(
            $"<w:styles xmlns:w=\"{Word}\">{corpo}</w:styles>"))));

    private async Task ConferirLimiteAsync(
        FormatoDeArquivo formato, byte[] conteudo, string limite, int valor, bool passa)
    {
        var opcao = (limite, valor.ToString());
        if (passa)
        {
            Assert.Equal(2, (await ExtrairAsync(formato, conteudo, opcao)).Paragrafos.Count);
        }
        else
        {
            Assert.Equal(Grande, await RecusarAsync(formato, conteudo, opcao));
        }
    }

    private async Task<string> RecusarAsync(
        FormatoDeArquivo formato, byte[] conteudo, params (string, string)[] opcoes) =>
        (await Assert.ThrowsAsync<ArquivoRecusadoException>(
            () => ExtrairAsync(formato, conteudo, opcoes))).Message;

    private async Task<TextoExtraido> ExtrairAsync(
        FormatoDeArquivo formato, byte[] conteudo, params (string, string)[] opcoes)
    {
        await using var servicos = Servicos(opcoes);
        return await servicos.GetRequiredService<IExtratorDeTexto>()
            .ExtrairAsync(formato, new MemoryStream(conteudo), Cancelamento);
    }

    private ServiceProvider Servicos(
        (string Nome, string Valor)[] opcoes, ILeitorDeArquivo? leitor = null)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(opcoes.Select(
                o => KeyValuePair.Create($"Indexacao:{o.Nome}", (string?)o.Valor)))
            .Build();
        var servicos = new ServiceCollection()
            .AddInfrastructure(config)
            .AddLogging(l => l.AddProvider(_log));
        if (leitor is not null)
        {
            servicos.RemoveAll<ILeitorDeArquivo>().AddSingleton(leitor);
        }

        return servicos.BuildServiceProvider();
    }

    private sealed class LeitorTravado(ManualResetEventSlim solta) : ILeitorDeArquivo
    {
        public FormatoDeArquivo Formato => FormatoDeArquivo.Pdf;

        public void Ler(Stream arquivo, ColetorDeParagrafos coletor) => solta.Wait();
    }
}
