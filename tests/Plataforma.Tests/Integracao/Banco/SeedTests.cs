using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Plataforma.Application.Comum;
using Plataforma.Application.Documentos;
using Plataforma.Application.Indexacao;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Organizacoes;
using Plataforma.Domain.Usuarios;
using Plataforma.Infrastructure.Banco;
using Plataforma.Infrastructure.Seed;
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
        await documentos.ExecuteDeleteAsync(Cancelamento);

        (codigo, saida) = await SemearAsync(banco);

        Assert.True(codigo == 0, saida);
        Assert.Contains("Linhas gravadas: 61", saida);
        Assert.Contains("O arquivo de demonstração não vai ser enviado", saida);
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
        await SemearAsync(null);
        Assert.Empty(api.Armazenamento.Arquivos);

        // O cadastro já existe, sem o arquivo. Repetir não troca o que já foi enviado.
        await SemearAsync(api.Armazenamento);
        var (caminho, arquivo) = Assert.Single(api.Armazenamento.Arquivos);
        await SemearAsync(api.Armazenamento);
        Assert.Equal(arquivo, Assert.Single(api.Armazenamento.Arquivos).Value);
        Assert.Equal(
            $"org/{Ids.Empresa.Aurora}/equipe/{Ids.Equipe.Juridico}/{Ids.De(301)}.pdf", caminho);
        Assert.True(await api.Services.GetRequiredService<CicloDeIndexacao>()
            .ExecutarAsync(Cancelamento));

        await using var escopo = banco.Abrir(Ids.Empresa.Aurora);
        var manual = await escopo.Banco.Documentos.SingleAsync(d => d.Id == Ids.De(301), Cancelamento);
        Assert.Equal((StatusIndexacao.Indexado, 2), (manual.StatusIndexacao, manual.TotalPaginas));
        var trechos = await escopo.Banco.TrechosDocumento.OrderBy(t => t.Ordem).ToListAsync(Cancelamento);
        Assert.Equal(
            [
                "Manual de Assinatura Digital", "1. Quando usar", "2. Tipos de assinatura",
                "3. Certificado digital", "4. Como assinar", "5. Guarda",
            ],
            trechos.Where(t => t.EhTitulo).Select(t => t.Conteudo));
        Assert.Equal(16, trechos.Count);

        // Depois de indexado, o seed não mexe mais no arquivo.
        api.Armazenamento.Arquivos.Clear();
        await SemearAsync(api.Armazenamento);
        Assert.Empty(api.Armazenamento.Arquivos);

        async Task SemearAsync(IArmazenamento? arquivos)
        {
            await using var dono = FabricaDeMigrations.Criar(banco.ConexaoDoDono);
            await new Semeador(dono, relogio, Senha, arquivos).ExecutarAsync(Cancelamento);
        }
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
    [InlineData("--destino", "127.0.0.1/nenhum", "--forcar")]
    public async Task Argumento_desconhecido_ou_incompleto_e_erro(params string[] argumentos)
    {
        var (codigo, saida) = await SemearAsync(
            ApiDeTeste.ConexaoFalsa, "Development", Senha, argumentos);

        Assert.Equal(1, codigo);
        Assert.Contains("Uso: seed [--destino host/banco]", saida);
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
