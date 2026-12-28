using System.Text;
using Plataforma.Application.Indexacao;
using Plataforma.Domain.Documentos;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Unidade.Indexacao;

/// <summary>Do texto extraído aos trechos e blocos.</summary>
public sealed class TextoTests
{
    private const int MaiorTrecho = 2_000;

    private static readonly Documento Documento = Exemplos.Documento(
        Exemplos.Equipe(Exemplos.Empresa()), Exemplos.SuperAdmin());

    [Theory]
    [InlineData("  Prazo \t\r\n de\u00A0entrega ", "Prazo de entrega")]
    [InlineData("nulo\0 e sino\a", "nulo e sino")]
    [InlineData("a\uD83Db \uDE00c \uD83D\uDE00", "ab c \uD83D\uDE00")]
    [InlineData("con\u00ADtrato\u200B \uFEFF\uFFFE", "contrato")]
    [InlineData("o\uFB01cial, a\uFB02ição", "oficial, aflição")]
    [InlineData("acao\u0303 ate\u0301", "acaõ até")]
    [InlineData("\0 \u200B", "")]
    public void Limpa_o_que_o_banco_recusa_e_o_que_atrapalha_a_busca(string texto, string esperado)
    {
        var limpo = TextoLimpo.De(texto);

        Assert.Equal(esperado, limpo);
        // Falha se sobrar metade de um par, como faria o banco.
        new UTF8Encoding(false, throwOnInvalidBytes: true).GetBytes(limpo);
    }

    [Theory]
    [InlineData("4.3 Aditivos contratuais.", true, "seção 4.3")]
    [InlineData("2 Escopo", false, "seção 2")]
    [InlineData("7. Aprovação de aditivos.", false, "seção 7")]
    [InlineData("Cláusula 4 – Multas", true, "cláusula 4")]
    [InlineData("CAPÍTULO IV", true, "capítulo IV")]
    [InlineData("Seção crítica", false, "Seção crítica")]
    [InlineData("Prazo de entrega:", false, "Prazo de entrega")]
    [InlineData("10.000 sacos de cimento", false, "seção 10.000")]
    [InlineData("4.3 aditivos em letra minúscula", false, "seção 4.3")]
    public void Titulo_da_o_nome_da_secao(string titulo, bool semFormatacao, string secao)
    {
        Assert.Equal(semFormatacao, Titulos.TemNumeroDeSecao(titulo));
        Assert.Equal(secao, Titulos.Secao(titulo));
    }

    [Fact]
    public void Secao_cabe_na_coluna()
    {
        Assert.Equal(TrechoDocumento.TamanhoSecao, Titulos.Secao(new string('t', 500)).Length);

        // O corte cairia entre as metades do caractere.
        var comPar = Titulos.Secao(new string('t', TrechoDocumento.TamanhoSecao - 2) + "\uD83D\uDE00 fim");
        Assert.Equal(new string('t', TrechoDocumento.TamanhoSecao - 2) + "…", comPar);
    }

    [Fact]
    public void Trecho_leva_a_ordem_a_pagina_e_a_secao_do_titulo_acima()
    {
        var trechos = Montar(
            new Paragrafo(1, "Antes de tudo."),
            new Paragrafo(1, "4.3 Aditivos.") { EhTitulo = true },
            new Paragrafo(2, "Vão ao Jurídico."));

        Assert.Equal(
            [
                (1, 1, null, "Antes de tudo.", false),
                (2, 1, "seção 4.3", "4.3 Aditivos.", true),
                (3, 2, "seção 4.3", "Vão ao Jurídico.", false),
            ],
            trechos.Select(t => (t.Ordem, t.Pagina, t.Secao, t.Conteudo, t.EhTitulo)));
        Assert.All(trechos, t => Assert.Equal(
            (Documento.Id, Documento.EquipeId), (t.DocumentoId, t.EquipeId)));
    }

    [Fact]
    public void Paragrafo_longo_e_dividido_por_frase_sem_parar_em_abreviacao()
    {
        var enchimento = string.Join(' ', Enumerable.Repeat("palavra", 115));

        var trechos = Montar(new Paragrafo(
            1,
            "O art. 5 da norma vale para o Sr. Nelson e o valor de R$ 1.000,00. Sim. Ele assina o termo "
                + $"no mesmo dia! O resto {enchimento} acaba aqui."));

        Assert.Equal(
            [
                "O art. 5 da norma vale para o Sr. Nelson e o valor de R$ 1.000,00.",
                "Sim. Ele assina o termo no mesmo dia!",
                $"O resto {enchimento} acaba aqui.",
            ],
            trechos.Select(t => t.Conteudo));
    }

    [Fact]
    public void Paragrafo_de_120_palavras_fica_inteiro_e_frase_maior_e_cortada_sem_perder_nada()
    {
        var limite = string.Join(' ', Enumerable.Range(1, 120).Select(i => $"p{i}."));
        var semPonto = string.Join(' ', Enumerable.Range(1, 500).Select(i => $"p{i}"));

        Assert.Equal(limite, Assert.Single(Montar(new Paragrafo(1, limite))).Conteudo);
        var cortado = Montar(new Paragrafo(1, semPonto)).Select(t => t.Conteudo).ToList();
        Assert.Equal(5, cortado.Count);
        Assert.All(cortado, c => Assert.InRange(c.Split(' ').Length, 1, 120));
        Assert.Equal(semPonto, string.Join(' ', cortado));
    }

    [Theory]
    [InlineData("x")]
    [InlineData("\uD83D\uDE00")]
    [InlineData("art. A ")]
    public void Texto_sem_onde_cortar_ainda_vira_trechos_de_tamanho_limitado(string pedaco)
    {
        var texto = "y" + string.Concat(Enumerable.Repeat(pedaco, 200_000)).TrimEnd();

        var trechos = Montar(new Paragrafo(1, texto));

        Assert.All(trechos, t => Assert.InRange(t.Conteudo.Length, 1, MaiorTrecho));
        Assert.All(trechos, t => Assert.False(char.IsLowSurrogate(t.Conteudo[0])));
        Assert.Equal(
            texto.Replace(" ", ""), string.Concat(trechos.Select(t => t.Conteudo)).Replace(" ", ""));
    }

    [Fact]
    public void Blocos_cobrem_tudo_repetindo_um_trecho_e_comecam_em_ordens_diferentes()
    {
        var trechos = Montar(
            [.. Enumerable.Range(1, 40).Select(i => new Paragrafo(1, $"{i} {new string('a', 500)}"))]);

        var blocos = MontadorDeBlocos.Montar(trechos);

        Assert.Equal((1, 6), (blocos[0].OrdemInicial, blocos[0].OrdemFinal));
        Assert.Equal(40, blocos[^1].OrdemFinal);
        foreach (var (anterior, bloco) in blocos.Zip(blocos.Skip(1)))
        {
            Assert.Equal(anterior.OrdemFinal, bloco.OrdemInicial);
        }

        Assert.All(blocos, b => Assert.InRange(b.Tokens, 1, 800));
        Assert.StartsWith("6 a", blocos[1].Conteudo);
    }

    [Fact]
    public void Trecho_que_nao_cabe_junto_do_anterior_abre_o_bloco_sozinho()
    {
        var trechos = Montar(
            [.. Enumerable.Range(1, 3).Select(i => new Paragrafo(1, new string('a', 1_900)))]);

        Assert.Equal(
            [(1, 1), (2, 2), (3, 3)],
            MontadorDeBlocos.Montar(trechos).Select(b => (b.OrdemInicial, b.OrdemFinal)));
        Assert.Empty(MontadorDeBlocos.Montar([]));
    }

    private static List<TrechoDocumento> Montar(params Paragrafo[] paragrafos) =>
        MontadorDeTrechos.Montar(Documento, paragrafos, Exemplos.Agora);
}
