using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Plataforma.Application.Documentos;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Documentos;

/// <summary>Lista, situação e link.</summary>
public sealed class DocumentosTests(ApiComBanco api) : IClassFixture<ApiComBanco>
{
    private const string NaoExiste = "Este documento não existe.";
    private const string SemArquivo = "O arquivo deste documento não está disponível.";
    private const string JaSubstituido = "Este documento já foi substituído por uma nova versão.";

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lista_so_os_da_equipe_do_mais_recente_ao_mais_antigo()
    {
        var cena = await CriarCenaAsync();
        var antigo = await cena.Empresa.DocumentoAsync(cena.Equipe, cena.Diretor, "Antigo");
        var novo = await cena.Empresa.DocumentoAsync(
            cena.Equipe, cena.Diretor, "Novo", Exemplos.Agora.AddDays(1));
        var outra = await cena.Empresa.EquipeAsync("Jurídico");
        await cena.Empresa.DocumentoAsync(outra, cena.Empresa.Admin);
        await api.MudarComoAsync(cena.Empresa.Id, async banco => (await banco.Documentos
            .SingleAsync(d => d.Id == antigo.Id, Cancelamento)).RecusarIndexacao("Sem texto."));

        var resposta = await api.LerAsync(cena.Endereco, cena.Token);

        await resposta.ConferirJsonAsync(JsonSerializer.Serialize(new[]
        {
            Esperado(novo, "Novo", "Pendente", null, "2026-12-23T"),
            Esperado(antigo, "Antigo", "Erro", "Sem texto.", "2026-12-22T"),
        }));

        object Esperado(
            Documento documento, string titulo, string indexacao, string? erro, string dia) => new
            {
                id = documento.Id,
                equipeId = cena.Equipe,
                equipeNome = "Compras",
                titulo,
                tipo = "Norma",
                status = "Vigente",
                statusIndexacao = indexacao,
                erroIndexacao = erro,
                substituiDocumentoId = (Guid?)null,
                nomeArquivo = "norma.pdf",
                mimeType = "application/pdf",
                tamanhoBytes = 1_000,
                enviadoPor = new { id = cena.Diretor.Id, nome = "Beatriz" },
                criadoEm = Instante(documento.CriadoEm, dia),
            };
    }

    [Fact]
    public async Task Alterna_entre_revogado_e_vigente()
    {
        var cena = await CriarCenaAsync();
        var documento = await cena.Empresa.DocumentoAsync(cena.Equipe, cena.Diretor);

        foreach (var status in new[] { "Revogado", "Revogado", "Vigente", "Vigente" })
        {
            var corpo = await (await MudarStatusAsync(cena, documento.Id, status)).LerCorpoAsync();
            Assert.Equal(documento.Id, corpo.GetProperty("id").GetGuid());
            Assert.Equal(status, corpo.GetProperty("status").GetString());
        }
    }

    [Theory]
    [InlineData("Substituido")]
    [InlineData("vigente")]
    [InlineData("0")]
    [InlineData(null)]
    public async Task So_aceita_vigente_e_revogado(string? status)
    {
        var cena = await CriarCenaAsync();
        var documento = await cena.Empresa.DocumentoAsync(cena.Equipe, cena.Diretor);

        await (await MudarStatusAsync(cena, documento.Id, status))
            .ConferirCamposAsync(("status", "Status inválido."));
    }

    [Theory]
    [InlineData("Vigente")]
    [InlineData("Revogado")]
    public async Task Substituido_no_meio_do_pedido_nao_volta_a_valer(string status)
    {
        var cena = await CriarCenaAsync();
        var documento = await cena.Empresa.DocumentoAsync(cena.Equipe, cena.Diretor);
        if (status == "Vigente")
        {
            await MudarStatusAsync(cena, documento.Id, "Revogado");
        }

        await using var outro = api.Banco.Abrir(cena.Empresa.Id);
        var processo = await outro.FixarConexaoAsync();
        await using var transacao = await outro.Banco.Database.BeginTransactionAsync(Cancelamento);
        await outro.Banco.Documentos.Where(d => d.Id == documento.Id).ExecuteUpdateAsync(
            s => s.SetProperty(d => d.Status, StatusDocumento.Substituido), Cancelamento);

        var pedido = MudarStatusAsync(cena, documento.Id, status);
        await api.Banco.EsperarParadosPorAsync(processo, 1);
        await transacao.CommitAsync(Cancelamento);

        await (await pedido).ConferirRecusaAsync(HttpStatusCode.Conflict, "Conflito", JaSubstituido);
        // De novo, agora sem a disputa.
        await (await MudarStatusAsync(cena, documento.Id, status))
            .ConferirRecusaAsync(HttpStatusCode.Conflict, "Conflito", JaSubstituido);
    }

    [Theory]
    [InlineData("Revogado", "Vigente")]
    [InlineData("Vigente", "Revogado")]
    public async Task Duas_mudancas_ao_mesmo_tempo_valem_na_ordem_em_que_chegam(
        string primeira, string segunda)
    {
        var cena = await CriarCenaAsync();
        var documento = await cena.Empresa.DocumentoAsync(cena.Equipe, cena.Diretor);
        // O pedido lê o oposto do que quer gravar; senão, ele não teria o que mudar.
        await MudarStatusAsync(cena, documento.Id, primeira);
        await using var outro = api.Banco.Abrir(cena.Empresa.Id);
        var processo = await outro.FixarConexaoAsync();
        await using var transacao = await outro.Banco.Database.BeginTransactionAsync(Cancelamento);
        await outro.Banco.Documentos.Where(d => d.Id == documento.Id).ExecuteUpdateAsync(
            s => s.SetProperty(d => d.Status, Enum.Parse<StatusDocumento>(segunda)), Cancelamento);

        var pedido = MudarStatusAsync(cena, documento.Id, segunda);
        await api.Banco.EsperarParadosPorAsync(processo, 1);
        await transacao.CommitAsync(Cancelamento);

        Assert.Equal(segunda, (await (await pedido).LerCorpoAsync()).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Link_vale_cinco_minutos_e_so_o_docx_leva_o_nome_para_baixar()
    {
        const string nome = "Política & preços #1.docx";
        var cena = await CriarCenaAsync();
        var pdf = await cena.Empresa.DocumentoAsync(cena.Equipe, cena.Diretor);
        var docx = await (await api.EnviarAsync(
                HttpMethod.Post, cena.Endereco, ArquivoDeTeste.NovoDocx(nome).Formulario(),
                token: cena.Token))
            .LerCorpoAsync(HttpStatusCode.Accepted);
        var links = api.Api.Armazenamento.Links;
        links.Clear();

        var resposta = await api.LerAsync($"{cena.Endereco}/{pdf.Id}/arquivo", cena.Token);
        await api.LerAsync($"{cena.Endereco}/{docx.GetProperty("id").GetGuid()}/arquivo", cena.Token);

        // O link sai como veio, sem desfazer o que está codificado nele.
        await resposta.ConferirJsonAsync(
            $$"""{ "url": "https://arquivos.exemplo/{{pdf.CaminhoStorage}}?token=a%20b" }""");
        Assert.Equal([null, nome], links.Select(l => l.BaixarComo));
        Assert.All(links, l => Assert.Equal(TimeSpan.FromMinutes(5), l.Validade));
    }

    [Fact]
    public async Task Link_diz_se_o_arquivo_falta_ou_se_o_servico_falhou()
    {
        var cena = await CriarCenaAsync();
        var documento = await cena.Empresa.DocumentoAsync(cena.Equipe, cena.Diretor);
        var armazenamento = api.Api.Armazenamento;
        armazenamento.Arquivos.Clear();
        var endereco = $"{cena.Endereco}/{documento.Id}/arquivo";
        try
        {
            await (await api.LerAsync(endereco, cena.Token))
                .ConferirRecusaAsync(HttpStatusCode.NotFound, "Não encontrado", SemArquivo);
            armazenamento.FalhaNoLink = new ArmazenamentoException(demorou: false);
            await (await api.LerAsync(endereco, cena.Token)).ConferirRecusaAsync(
                HttpStatusCode.ServiceUnavailable,
                "Armazenamento indisponível",
                "O armazenamento de arquivos está indisponível. Tente de novo em instantes.");
            armazenamento.FalhaNoLink = new ArmazenamentoException(demorou: true);
            await (await api.LerAsync(endereco, cena.Token)).ConferirRecusaAsync(
                HttpStatusCode.GatewayTimeout,
                "Tempo esgotado",
                "O armazenamento de arquivos demorou demais para responder. Tente de novo em "
                    + "instantes.");
        }
        finally
        {
            armazenamento.FalhaNoLink = null;
        }
    }

    /// <summary>Quem dirige as duas equipes também não alcança o documento pelo endereço da outra.</summary>
    [Fact]
    public async Task Documento_de_outra_equipe_ou_empresa_nao_existe()
    {
        var cena = await CriarCenaAsync();
        var outra = await cena.Empresa.EquipeAsync("Jurídico", (cena.Diretor, PapelEquipe.Diretor));
        var documento = await cena.Empresa.DocumentoAsync(outra, cena.Diretor);
        var deFora = await CriarCenaAsync();
        var documentoDeFora = await deFora.Empresa.DocumentoAsync(deFora.Equipe, deFora.Diretor);

        foreach (var id in new[] { documento.Id, documentoDeFora.Id, Guid.NewGuid() })
        {
            var endereco = $"{cena.Endereco}/{id}";
            await RecusarAsync(api.LerAsync($"{endereco}/arquivo", cena.Token));
            await RecusarAsync(MudarStatusAsync(cena, id, "Substituido"));
            await RecusarAsync(api.EnviarAsync(
                HttpMethod.Post, $"{endereco}/substituir", ArquivoDeTeste.Campos("", null),
                token: cena.Token));
        }

        await (await api.LerAsync(cena.Endereco, deFora.Token)).ConferirRecusaAsync(
            HttpStatusCode.NotFound, "Não encontrado", "Esta equipe não existe.");

        static async Task RecusarAsync(Task<HttpResponseMessage> pedido) =>
            await (await pedido).ConferirRecusaAsync(
                HttpStatusCode.NotFound, "Não encontrado", NaoExiste);
    }

    private Task<HttpResponseMessage> MudarStatusAsync(Cena cena, Guid id, string? status) =>
        api.EnviarAsync(
            HttpMethod.Patch, $"{cena.Endereco}/{id}/status", new { status }, token: cena.Token);

    private static string Instante(DateTimeOffset instante, string dia)
    {
        var texto = instante.UtcDateTime.ToString(
            "yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture);
        Assert.StartsWith(dia, texto);
        return texto;
    }

    private async Task<Cena> CriarCenaAsync()
    {
        var empresa = await api.CriarEmpresaAsync();
        var diretor = await empresa.PessoaAsync("Beatriz");
        var equipe = await empresa.EquipeAsync("Compras", (diretor, PapelEquipe.Diretor));
        return new Cena(empresa, diretor, equipe, (await api.AbrirSessaoAsync(diretor)).Token);
    }

    private sealed record Cena(EmpresaDeTeste Empresa, Usuario Diretor, Guid Equipe, string Token)
    {
        public string Endereco => $"/api/equipes/{Equipe}/documentos";
    }
}
