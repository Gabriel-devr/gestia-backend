using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;
using Plataforma.Application.Comum;
using Plataforma.Application.Documentos;
using Plataforma.Application.Indexacao;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Usuarios;
using Plataforma.Infrastructure.Banco;
using Plataforma.Infrastructure.Seed;
using Plataforma.Infrastructure.Tempo;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Banco;

public sealed class SeedTests(ServidorDeTeste servidor, BancoDeTeste comum)
    : IClassFixture<BancoDeTeste>
{
    private const string Senha = "senha só deste teste";

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Roda_duas_vezes_sem_duplicar_nem_mudar_o_que_existe()
    {
        await using var banco = await BancoDeTeste.CriarExclusivoAsync(servidor);

        var (codigo, saida) = await SemearAsync(banco);
        Assert.True(codigo == 0, saida);
        await using var escopo = banco.Abrir(Ids.Empresa.Aurora);
        var lido = escopo.Banco;
        var hash = await lido.Usuarios.Where(u => u.Id == Ids.Pessoa.Marina)
            .Select(u => u.SenhaHash).SingleAsync(Cancelamento);

        (codigo, saida) = await SemearAsync(banco);

        Assert.True(codigo == 0, saida);
        Assert.Contains("Linhas gravadas: 0", saida);
        Assert.Equal(12, await lido.Organizacoes.IgnoreQueryFilters().CountAsync(Cancelamento));
        Assert.Equal(45, await lido.Usuarios.IgnoreQueryFilters().CountAsync(Cancelamento));
        Assert.Equal(4, await lido.Equipes.IgnoreQueryFilters().CountAsync(Cancelamento));
        Assert.Equal(
            [("Compras", 11), ("Engenharia de Projetos", 23), ("Jurídico", 8)],
            (await lido.Equipes.OrderBy(e => e.Nome)
                .Select(e => new
                {
                    e.Nome,
                    Membros = lido.MembrosEquipe.Count(m => m.EquipeId == e.Id && m.SaiuEm == null),
                })
                .ToListAsync(Cancelamento)).Select(e => (e.Nome, e.Membros)));

        var marina = await lido.Usuarios.SingleAsync(u => u.Id == Ids.Pessoa.Marina, Cancelamento);
        Assert.Equal(("Marina Couto", "marina.couto@aurora.com.br"), (marina.Nome, marina.Email));
        Assert.Equal(hash, marina.SenhaHash);
        Assert.Equal(
            PasswordVerificationResult.Success,
            new PasswordHasher<Usuario>().VerifyHashedPassword(marina, marina.SenhaHash, Senha));
    }

    [Fact]
    public async Task Acervo_entra_em_banco_que_ja_tinha_empresas_e_pessoas()
    {
        await using var banco = await BancoDeTeste.CriarExclusivoAsync(servidor);
        var (codigo, saida) = await SemearAsync(banco);
        Assert.True(codigo == 0, saida);
        await using var escopo = banco.Abrir(Ids.Empresa.Aurora);
        var documentos = escopo.Banco.Documentos.IgnoreQueryFilters();
        await escopo.Banco.Relatorios.IgnoreQueryFilters().ExecuteDeleteAsync(Cancelamento);
        await escopo.Banco.Acoes.IgnoreQueryFilters().ExecuteDeleteAsync(Cancelamento);
        await escopo.Banco.Decisoes.IgnoreQueryFilters().ExecuteDeleteAsync(Cancelamento);
        await escopo.Banco.Consultas.IgnoreQueryFilters().ExecuteDeleteAsync(Cancelamento);
        await documentos.ExecuteDeleteAsync(Cancelamento);

        (codigo, saida) = await SemearAsync(banco);

        Assert.True(codigo == 0, saida);
        // Os meses dos relatórios, e com eles as fontes, dependem do dia em que o seed roda.
        var relatorios = await escopo.Banco.Relatorios.AsNoTracking()
            .Include(r => r.Fontes).ToListAsync(Cancelamento);
        Assert.Equal(4, relatorios.Count);
        var doRelatorio = relatorios.Sum(r => 1 + r.Fontes.Count);
        Assert.Contains($"Linhas gravadas: {215 + doRelatorio}", saida);
        Assert.DoesNotContain("faltam os vetores", saida);
        Assert.Contains("Os arquivos de demonstração não vão ser enviados", saida);
        // Só os da empresa: o do outro cliente fica de fora.
        var lidos = await escopo.Banco.Documentos.AsNoTracking()
            .Include(d => d.EnviadoPor).ToListAsync(Cancelamento);
        Assert.Equal(60, lidos.Count);
        Assert.Equal(3, lidos.Count(d => d.StatusIndexacao == StatusIndexacao.Erro));
        Assert.Equal(
            "Manual de Assinatura Digital",
            Assert.Single(lidos, d => d.StatusIndexacao == StatusIndexacao.Pendente).Titulo);
        Assert.Equal(
            [(Ids.Equipe.Juridico, 19), (Ids.Equipe.Compras, 12), (Ids.Equipe.Projetos, 29)],
            new[] { Ids.Equipe.Juridico, Ids.Equipe.Compras, Ids.Equipe.Projetos }
                .Select(e => (e, lidos.Count(d => d.EquipeId == e))));

        var politica = lidos.Single(d => d.Id == Ids.De(311));
        Assert.Equal(
            ("Política de Compras 2026", "politica-de-compras-2026.pdf", 1_276_000, "Beatriz Lemos"),
            (politica.Titulo, politica.NomeArquivo, politica.TamanhoBytes, politica.EnviadoPor.Nome));
        Assert.Equal(
            StatusDocumento.Substituido,
            lidos.Single(d => d.Id == politica.SubstituiDocumentoId).Status);
    }

    [Fact]
    public async Task Documento_na_fila_ganha_um_arquivo_e_o_worker_o_indexa()
    {
        await using var banco = await BancoDeTeste.CriarExclusivoAsync(servidor);
        await using var api = new ApiDeTeste(banco);
        var relogio = api.Services.GetRequiredService<IRelogio>();
        var arquivos = api.Armazenamento.Arquivos;
        await SemearAsync(null);
        Assert.Empty(arquivos);

        // O cadastro já existe, sem o arquivo. Repetir não troca o que já foi enviado.
        await SemearAsync(api.Armazenamento);
        var caminho = $"org/{Ids.Empresa.Aurora}/equipe/{Ids.Equipe.Juridico}/{Ids.De(301)}.pdf";
        var enviado = arquivos[caminho];
        await SemearAsync(api.Armazenamento);
        Assert.Equal(61, arquivos.Count);
        Assert.Same(enviado.Conteudo, arquivos[caminho].Conteudo);
        Assert.True(await api.Services.GetRequiredService<CicloDeIndexacao>()
            .ExecutarAsync(Cancelamento));

        await using var escopo = banco.Abrir(Ids.Empresa.Aurora);
        var manual = await escopo.Banco.Documentos.SingleAsync(d => d.Id == Ids.De(301), Cancelamento);
        Assert.Equal((StatusIndexacao.Indexado, 2), (manual.StatusIndexacao, manual.TotalPaginas));
        var trechos = await escopo.Banco.TrechosDocumento
            .Where(t => t.DocumentoId == manual.Id).OrderBy(t => t.Ordem).ToListAsync(Cancelamento);
        Assert.Equal(
            [
                "Manual de Assinatura Digital", "1. Quando usar", "2. Tipos de assinatura",
                "3. Certificado digital", "4. Como assinar", "5. Guarda",
            ],
            trechos.Where(t => t.EhTitulo).Select(t => t.Conteudo));
        Assert.Equal(16, trechos.Count);

        // Depois de indexado, o seed não mexe mais no arquivo.
        arquivos.Clear();
        await SemearAsync(api.Armazenamento);
        Assert.Equal(60, arquivos.Count);
        Assert.False(arquivos.ContainsKey(caminho));

        async Task SemearAsync(IArmazenamento? armazenamento)
        {
            await using var dono = FabricaDeMigrations.Criar(banco.ConexaoDoDono);
            await new Semeador(dono, relogio, Senha, armazenamento, null).ExecutarAsync(Cancelamento);
        }
    }

    /// <summary>
    /// O arquivo de cada documento, lido pelo mesmo leitor da indexação, tem os trechos na página que a
    /// citação informa.
    /// </summary>
    [Fact]
    public async Task Arquivos_trazem_os_trechos_na_pagina_da_citacao()
    {
        await using var banco = await BancoDeTeste.CriarExclusivoAsync(servidor);
        await using var api = new ApiDeTeste(banco);
        await using (var dono = FabricaDeMigrations.Criar(banco.ConexaoDoDono))
        {
            await new Semeador(
                dono, api.Services.GetRequiredService<IRelogio>(), Senha, api.Armazenamento, null)
                .ExecutarAsync(Cancelamento);
        }

        var extrator = api.Services.GetRequiredService<IExtratorDeTexto>();
        await using var escopo = banco.Abrir(Ids.Empresa.Aurora);
        var documentos = await escopo.Banco.Documentos.AsNoTracking()
            .Where(d => escopo.Banco.TrechosDocumento.Any(t => t.DocumentoId == d.Id))
            .ToListAsync(Cancelamento);
        Assert.Equal(10, documentos.Count);
        foreach (var documento in documentos)
        {
            var trechos = await escopo.Banco.TrechosDocumento.Where(t => t.DocumentoId == documento.Id)
                .OrderBy(t => t.Ordem).Select(t => new { t.Pagina, t.Conteudo }).ToListAsync(Cancelamento);
            using var arquivo = new MemoryStream(
                api.Armazenamento.Arquivos[documento.CaminhoStorage].Conteudo);
            var texto = await extrator.ExtrairAsync(
                FormatoDeArquivo.De(documento.MimeType)!, arquivo, Cancelamento);
            Assert.Equal(documento.TotalPaginas, texto.TotalPaginas);
            Assert.All(trechos, t => Assert.Contains(
                t.Conteudo,
                string.Join(' ', texto.Paragrafos.Where(p => p.Pagina == t.Pagina).Select(p => p.Texto))));
        }
    }

    [Fact]
    public async Task Blocos_entram_quando_os_vetores_chegam_e_o_assistente_passa_a_achar()
    {
        await using var banco = await BancoDeTeste.CriarExclusivoAsync(servidor);
        await using var api = new ApiDeTeste(banco);
        var relogio = api.Services.GetRequiredService<IRelogio>();
        Assert.Equal(11, await SemearAsync(null));
        await using var escopo = banco.Abrir(Ids.Empresa.Aurora);
        Assert.False(await escopo.Banco.BlocosBusca.AnyAsync(Cancelamento));

        var vetores = await VetoresDoSeed.GerarAsync(
            "modelo-de-embedding", api.Ia, relogio, Cancelamento);
        // Um texto que mudou depois de os vetores serem gerados.
        var (resumo, _) = vetores.Vetores.First();
        Assert.Equal(1, await SemearAsync(vetores with
        {
            Vetores = vetores.Vetores.Where(v => v.Key != resumo).ToDictionary(),
        }));
        Assert.Equal(0, await SemearAsync(vetores));
        Assert.Equal(0, await SemearAsync(null));

        Assert.Equal(
            11, await escopo.Banco.BlocosBusca.IgnoreQueryFilters().CountAsync(Cancelamento));
        var politica = await escopo.Banco.BlocosBusca.SingleAsync(
            b => b.DocumentoId == Ids.De(311), Cancelamento);
        Assert.Equal((1, 9), (politica.OrdemInicial, politica.OrdemFinal));
        Assert.Contains(api.Ia.Textos, t => t == ("Política de Compras 2026", politica.Conteudo));

        async Task<int> SemearAsync(VetoresDoSeed? vetores)
        {
            await using var dono = FabricaDeMigrations.Criar(banco.ConexaoDoDono);
            var semeador = new Semeador(dono, relogio, Senha, null, vetores);
            await semeador.ExecutarAsync(Cancelamento);
            return semeador.DocumentosSemBlocos;
        }
    }

    /// <summary>
    /// Os vetores que vão com o código servem para os textos de hoje. Se um texto mudou, gere-os de novo.
    /// </summary>
    [Fact]
    public async Task Vetores_guardados_cobrem_todos_os_textos()
    {
        var guardados = VetoresDoSeed.Ler();
        Assert.NotNull(guardados);
        var ia = new IaFalsa();
        var esperados = await VetoresDoSeed.GerarAsync(
            guardados.Modelo, ia, new Relogio(TimeProvider.System, Options.Create(new OpcoesRelogio())),
            Cancelamento);
        Assert.Equal(esperados.Vetores.Keys.Order(), guardados.Vetores.Keys.Order());
    }

    /// <summary>O que o Rafael vê ao abrir o assistente na demonstração.</summary>
    [Fact]
    public async Task O_assistente_mostra_o_historico_e_as_sugestoes_da_demonstracao()
    {
        await using var banco = await BancoDeTeste.CriarExclusivoAsync(servidor);
        var (codigo, saida) = await SemearAsync(banco);
        Assert.True(codigo == 0, saida);
        await using var api = new ApiDeTeste(banco);
        using var rafael = ApiComBanco.ClienteDe(api);
        var login = await rafael.PostAsJsonAsync(
            "/api/auth/login", new { email = "rafael.nunes@aurora.com.br", senha = Senha }, Cancelamento);
        rafael.DefaultRequestHeaders.Authorization = new(
            "Bearer", (await login.LerCorpoAsync()).GetProperty("token").GetString());
        var endereco = $"/api/equipes/{Ids.Equipe.Compras}/consultas";

        var historico = (await (await rafael.GetAsync(endereco, Cancelamento)).LerCorpoAsync())
            .EnumerateArray().ToList();

        Assert.Equal(
            [
                ("Quem aprova um aditivo de contrato?", 2),
                ("Qual é o limite de diária em viagem internacional?", 0),
                ("Quantas cotações uma compra acima de R$ 10 mil exige?", 1),
                ("Compra de cimento por contrato anual é permitida?", 2),
            ],
            historico.Select(c => (
                c.GetProperty("pergunta").GetString(), c.GetProperty("citacoes").GetArrayLength())));
        Assert.Equal(
            "O gestor do contrato aprova aditivos de até R$ 50 mil, sem revisão jurídica. [1] Acima desse "
                + "valor, o aditivo vai para o Jurídico, que tem até 5 dias úteis para emitir parecer. [2]",
            historico[0].GetProperty("resposta").GetString());
        await (await rafael.GetAsync($"{endereco}/sugestoes", Cancelamento)).ConferirJsonAsync("""
            [
              "Quem aprova um aditivo de contrato?",
              "Qual é o prazo do Jurídico para emitir parecer?",
              "Quantas cotações uma compra acima de R$ 10 mil exige?"
            ]
            """);

        // Perguntar de novo não gasta a cota: a resposta do histórico ainda vale.
        var repetida = await rafael.PostAsJsonAsync(
            endereco, new { pergunta = "Quem aprova um aditivo de contrato?" }, Cancelamento);
        await repetida.LerCorpoAsync(System.Net.HttpStatusCode.Created);
        Assert.Empty(api.Ia.Perguntas);
    }

    /// <summary>O que as telas de equipes e de pessoas mostram na demonstração.</summary>
    [Fact]
    public async Task O_Admin_ve_as_equipes_e_as_pessoas_da_demonstracao()
    {
        await using var banco = await BancoDeTeste.CriarExclusivoAsync(servidor);
        var (codigo, saida) = await SemearAsync(banco);
        Assert.True(codigo == 0, saida);
        await using var api = new ApiDeTeste(banco);
        using var helena = ApiComBanco.ClienteDe(api);
        var login = await helena.PostAsJsonAsync(
            "/api/auth/login", new { email = "helena.prado@aurora.com.br", senha = Senha }, Cancelamento);
        helena.DefaultRequestHeaders.Authorization = new(
            "Bearer", (await login.LerCorpoAsync()).GetProperty("token").GetString());

        var equipes = await (await helena.GetAsync("/api/equipes", Cancelamento)).LerCorpoAsync();
        var pessoas = await (await helena.GetAsync("/api/usuarios", Cancelamento)).LerCorpoAsync();

        Assert.Equal(
            [
                ("Compras", "Beatriz Lemos", 11),
                ("Engenharia de Projetos", "André Sales", 23),
                ("Jurídico", "Marina Couto", 8),
            ],
            equipes.EnumerateArray().Select(e => (
                e.GetProperty("nome").GetString(),
                e.GetProperty("diretores")[0].GetProperty("nome").GetString(),
                e.GetProperty("totalMembros").GetInt32())));
        Assert.Equal(42, pessoas.GetArrayLength());
        Assert.Equal(
            ["André", "Beatriz", "Bruno", "Camila", "Daniela", "Eduardo", "Fábio", "Helena"],
            pessoas.EnumerateArray().Take(8)
                .Select(p => p.GetProperty("nome").GetString()!.Split(' ')[0]));
    }

    [Fact]
    public async Task Recusa_banco_com_empresa_de_verdade()
    {
        await comum.GravarAsync(Exemplos.Empresa());

        var (codigo, saida) = await SemearAsync(comum);

        Assert.Equal(1, codigo);
        Assert.Contains("empresas que não são do seed", saida);
        await using var escopo = comum.Abrir(Ids.Empresa.Aurora);
        Assert.False(await escopo.Banco.Organizacoes.AnyAsync(Cancelamento));
    }

    [Theory]
    [InlineData("Production", Senha, "não roda em produção")]
    [InlineData("Development", " ", "Seed__Senha")]
    public async Task Recusa_antes_de_abrir_a_conexao(string ambiente, string senha, string motivo)
    {
        var (codigo, saida) = await SemearAsync(ApiDeTeste.ConexaoFalsa, ambiente, senha);

        Assert.Equal(1, codigo);
        Assert.Contains(motivo, saida);
    }

    [Theory]
    [InlineData("--destino")]
    [InlineData("--destino", " ")]
    [InlineData("--destino=127.0.0.1/nenhum")]
    [InlineData("--forcar")]
    [InlineData("--gerar-vetores")]
    [InlineData("--destino", "127.0.0.1/nenhum", "--forcar")]
    public async Task Argumento_desconhecido_ou_incompleto_e_erro(params string[] argumentos)
    {
        var (codigo, saida) = await SemearAsync(
            ApiDeTeste.ConexaoFalsa, "Development", Senha, argumentos);

        Assert.Equal(1, codigo);
        Assert.Contains("Uso: seed [--destino host/banco] ou seed --gerar-vetores arquivo", saida);
    }

    [Theory]
    [InlineData]
    [InlineData("--destino", "outro.exemplo/postgres")]
    public async Task Fora_desta_maquina_recusa_sem_o_destino_certo_e_nao_mostra_a_conta(
        params string[] argumentos)
    {
        // O nome .invalid nunca resolve: tentar conectar daria exceção, e não recusa.
        var (codigo, saida) = await SemearAsync(
            "Host=banco.invalid;Database=postgres;Username=conta-secreta;Password=senha-secreta",
            "Development", Senha, argumentos);

        Assert.Equal(1, codigo);
        Assert.Contains("--destino banco.invalid/postgres", saida);
        Assert.DoesNotContain("secreta", saida);
    }

    private static Task<(int Codigo, string Saida)> SemearAsync(BancoDeTeste banco) =>
        SemearAsync(banco.ConexaoDoDono, "Development", Senha);

    private static async Task<(int Codigo, string Saida)> SemearAsync(
        string conexao, string ambiente, string senha, params string[] argumentos)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(
        [
            new("ConnectionStrings:Migracoes", conexao),
            new("Seed:Senha", senha),
        ]).Build();
        await using var saida = new StringWriter();
        var codigo = await ComandoSeed.ExecutarAsync(
            argumentos, config, new HostingEnvironment { EnvironmentName = ambiente }, saida,
            Cancelamento);
        return (codigo, saida.ToString());
    }
}
