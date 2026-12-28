using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Plataforma.Application.Documentos;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Equipes;
using Plataforma.Domain.Usuarios;
using Plataforma.Tests.Apoio;

namespace Plataforma.Tests.Integracao.Documentos;

/// <summary>Envio de documento novo e de nova versão.</summary>
public sealed class EnvioTests : IClassFixture<ApiComBanco>
{
    private const int Limite = 20 * 1024 * 1024;
    private const string Formato = "Envie um arquivo PDF ou DOCX.";
    private const string Grande = "O arquivo passa do limite de 20 MB.";
    private const string NaoVigente = "Só um documento vigente pode ser substituído.";

    private const string Duplicado = """
        {
          "status": 409,
          "title": "Conflito",
          "detail": "Este arquivo já foi enviado para a equipe.",
          "codigo": "documento_duplicado"
        }
        """;

    private readonly ApiComBanco _api;
    private readonly ArmazenamentoEmMemoria _armazenamento;

    public EnvioTests(ApiComBanco api)
    {
        _api = api;
        _armazenamento = api.Api.Armazenamento;
        _armazenamento.Arquivos.Clear();
        _armazenamento.AntesDeChegar = null;
        _armazenamento.NoEnvio = null;
        _armazenamento.NaExclusao = null;
    }

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Guarda_o_arquivo_e_responde_com_o_documento_na_fila()
    {
        var cena = await CriarCenaAsync();
        var arquivo = ArquivoDeTeste.NovoPdf("../Política de Compras.pdf");

        var resposta = await EnviarAsync(cena, arquivo.Formulario("  Política de Compras  ", "Manual"));

        var corpo = await resposta.LerCorpoAsync(HttpStatusCode.Accepted);
        var id = corpo.GetProperty("id").GetGuid();
        await resposta.ConferirJsonAsync(JsonSerializer.Serialize(new
        {
            id,
            equipeId = cena.Equipe,
            equipeNome = "Compras",
            titulo = "Política de Compras",
            tipo = "Manual",
            status = "Vigente",
            statusIndexacao = "Pendente",
            erroIndexacao = (string?)null,
            substituiDocumentoId = (Guid?)null,
            nomeArquivo = "../Política de Compras.pdf",
            mimeType = "application/pdf",
            tamanhoBytes = arquivo.Conteudo.Length,
            enviadoPor = new { id = cena.Diretor.Id, nome = "Beatriz" },
            criadoEm = corpo.GetProperty("criadoEm").GetString(),
        }));
        var (caminho, guardado) = Assert.Single(_armazenamento.Arquivos);
        Assert.Equal($"org/{cena.Empresa.Id}/equipe/{cena.Equipe}/{id}.pdf", caminho);
        Assert.Equal("application/pdf", guardado.MimeType);
        Assert.Equal(arquivo.Conteudo, guardado.Conteudo);
        await _api.MudarComoAsync(cena.Empresa.Id, async banco => Assert.Equal(
            Convert.ToHexStringLower(SHA256.HashData(arquivo.Conteudo)),
            (await banco.Documentos.SingleAsync(d => d.Id == id, Cancelamento)).HashSha256));
        Assert.Equal([id], await ListarAsync(cena));
    }

    [Fact]
    public async Task Docx_e_guardado_com_a_extensao_dele()
    {
        var cena = await CriarCenaAsync();

        var corpo = await (await EnviarAsync(cena, ArquivoDeTeste.NovoDocx().Formulario()))
            .LerCorpoAsync(HttpStatusCode.Accepted);

        Assert.Equal(ArquivoDeTeste.Docx, corpo.GetProperty("mimeType").GetString());
        Assert.EndsWith(".docx", Assert.Single(_armazenamento.Arquivos).Key);
    }

    [Fact]
    public async Task Sem_nada_aponta_os_tres_campos()
    {
        var cena = await CriarCenaAsync();

        await (await EnviarAsync(cena, ArquivoDeTeste.Campos("", null))).ConferirCamposAsync(
            ("arquivo", "Escolha um arquivo."),
            ("titulo", "Informe o título."),
            ("tipo", "Escolha o tipo."));
        await (await EnviarAsync(cena, ArquivoDeTeste.Campos(" ", "norma"))).ConferirCamposAsync(
            ("arquivo", "Escolha um arquivo."),
            ("titulo", "Informe o título."),
            ("tipo", "Escolha o tipo."));
    }

    public static TheoryData<string, string, byte[], string> ArquivosRecusados => new()
    {
        { "foto.png", "image/png", "%PDF-1.7"u8.ToArray(), Formato },
        { "vazio.pdf", ArquivoDeTeste.Pdf, [], "O arquivo está vazio." },
        { "foto.pdf", ArquivoDeTeste.Pdf, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A], Formato },
        { "norma.pdf", ArquivoDeTeste.Pdf, ArquivoDeTeste.NovoDocx().Conteudo, Formato },
        { "norma.docx", ArquivoDeTeste.Docx, "%PDF-1.7"u8.ToArray(), Formato },
        { "tabela.docx", ArquivoDeTeste.Docx, ArquivoDeTeste.Zip(null, "xl/workbook.xml"), Formato },
        {
            new string('n', 252) + ".pdf", ArquivoDeTeste.Pdf, "%PDF-1.7"u8.ToArray(),
            "O nome do arquivo passa de 255 caracteres."
        },
    };

    [Theory]
    [MemberData(nameof(ArquivosRecusados))]
    public async Task Recusa_o_arquivo_que_nao_serve(
        string nome, string mimeType, byte[] conteudo, string motivo)
    {
        var cena = await CriarCenaAsync();

        var resposta = await EnviarAsync(
            cena, new ArquivoDeTeste(nome, mimeType, conteudo).Formulario());

        await resposta.ConferirCamposAsync(("arquivo", motivo));
        Assert.Empty(_armazenamento.Arquivos);
    }

    [Fact]
    public async Task Os_limites_exatos_passam_e_um_a_mais_nao()
    {
        var cena = await CriarCenaAsync();
        var nome = new string('n', 251) + ".pdf";
        var titulo = new string('t', 200);

        var aceito = await EnviarAsync(
            cena, ArquivoDeTeste.NovoPdf(nome, Limite).Formulario($" {titulo} "));
        var grande = await EnviarAsync(
            cena, ArquivoDeTeste.NovoPdf(tamanho: Limite + 1).Formulario(titulo + "t"));

        var corpo = await aceito.LerCorpoAsync(HttpStatusCode.Accepted);
        Assert.Equal(Limite, corpo.GetProperty("tamanhoBytes").GetInt32());
        Assert.Equal(nome, corpo.GetProperty("nomeArquivo").GetString());
        Assert.Equal(titulo, corpo.GetProperty("titulo").GetString());
        await grande.ConferirCamposAsync(
            ("arquivo", Grande), ("titulo", "Use no máximo 200 caracteres."));
    }

    [Theory]
    [InlineData("No\0rma", "norma.pdf")]
    [InlineData("Norma", "no\0rma.pdf")]
    public async Task Caractere_nulo_e_recusado_como_nas_outras_rotas(string titulo, string nome)
    {
        var cena = await CriarCenaAsync();
        // O HttpClient não aceita o caractere no nome; outro cliente pode mandá-lo codificado.
        var corpo = $"""
            --x
            Content-Disposition: form-data; name=titulo

            {titulo}
            --x
            Content-Disposition: form-data; name=tipo

            Norma
            --x
            Content-Disposition: form-data; name=arquivo; filename*=UTF-8''{Uri.EscapeDataString(nome)}
            Content-Type: application/pdf

            %PDF-1.7
            --x--

            """.ReplaceLineEndings("\r\n");
        using var conteudo = new ByteArrayContent(Encoding.UTF8.GetBytes(corpo));
        conteudo.Headers.TryAddWithoutValidation("Content-Type", "multipart/form-data; boundary=x");

        await (await EnviarAsync(cena, conteudo)).ConferirRecusaAsync(
            HttpStatusCode.BadRequest, "Dados inválidos", "Dados inválidos.");
    }

    [Fact]
    public async Task Corpo_que_nao_e_formulario_da_415()
    {
        var cena = await CriarCenaAsync();

        var resposta = await EnviarAsync(cena, new StringContent("{}", Encoding.UTF8, "application/json"));

        await resposta.ConferirProblemaAsync(
            HttpStatusCode.UnsupportedMediaType, """{ "status": 415, "title": "Formato não aceito" }""");
    }

    [Fact]
    public async Task Mesmo_conteudo_e_recusado_na_equipe_mas_nao_em_outra()
    {
        var cena = await CriarCenaAsync();
        var arquivo = ArquivoDeTeste.NovoPdf();
        var outra = await cena.Empresa.EquipeAsync("Jurídico", (cena.Diretor, PapelEquipe.Diretor));
        await EnviarAsync(cena, arquivo.Formulario());

        await (await EnviarAsync(cena, (arquivo with { Nome = "outro.pdf" }).Formulario("Outro")))
            .ConferirProblemaAsync(HttpStatusCode.Conflict, Duplicado);
        Assert.Single(_armazenamento.Arquivos);
        Assert.Equal(
            HttpStatusCode.Accepted,
            (await EnviarAsync(cena with { Equipe = outra }, arquivo.Formulario())).StatusCode);
    }

    [Fact]
    public async Task Arquivo_que_falhou_na_indexacao_pode_ser_reenviado_e_substituido()
    {
        var cena = await CriarCenaAsync();
        var arquivo = ArquivoDeTeste.NovoPdf();
        var primeiro = await IdAsync(await EnviarAsync(cena, arquivo.Formulario()));
        await FalharIndexacaoAsync(primeiro);
        var segundo = await IdAsync(await EnviarAsync(cena, arquivo.Formulario()));
        await FalharIndexacaoAsync(segundo);

        var terceiro = await IdAsync(await EnviarAsync(cena, arquivo.Formulario(), segundo));

        Assert.Equal([terceiro, segundo, primeiro], await ListarAsync(cena));

        Task FalharIndexacaoAsync(Guid id) => _api.MudarComoAsync(cena.Empresa.Id, async banco =>
            (await banco.Documentos.SingleAsync(d => d.Id == id, Cancelamento))
                .RecusarIndexacao("Sem texto."));
    }

    [Fact]
    public async Task Nova_versao_toma_o_lugar_da_anterior_que_nao_volta_a_valer()
    {
        var cena = await CriarCenaAsync();
        var arquivo = ArquivoDeTeste.NovoPdf();
        var anterior = await IdAsync(await EnviarAsync(cena, arquivo.Formulario()));
        await (await EnviarAsync(cena, arquivo.Formulario(), anterior))
            .ConferirProblemaAsync(HttpStatusCode.Conflict, Duplicado);

        var nova = await (await EnviarAsync(
                cena, ArquivoDeTeste.NovoPdf().Formulario("Versão 2"), anterior))
            .LerCorpoAsync(HttpStatusCode.Accepted);

        Assert.Equal(anterior, nova.GetProperty("substituiDocumentoId").GetGuid());
        Assert.Equal("Vigente", nova.GetProperty("status").GetString());
        Assert.Equal("Substituido", await StatusAsync(cena, anterior));
        await (await _api.EnviarAsync(
                HttpMethod.Patch, $"{cena.Endereco}/{anterior}/status", new { status = "Vigente" },
                token: cena.Token))
            .ConferirRecusaAsync(
                HttpStatusCode.Conflict, "Conflito",
                "Este documento já foi substituído por uma nova versão.");
        // A recusa por não ser vigente vem antes da conferência dos campos.
        await (await EnviarAsync(cena, ArquivoDeTeste.Campos("", null), anterior))
            .ConferirRecusaAsync(HttpStatusCode.Conflict, "Conflito", NaoVigente);
        // O conteúdo da versão substituída volta a ser aceito.
        await IdAsync(await EnviarAsync(cena, arquivo.Formulario()));
    }

    [Fact]
    public async Task Mesmo_arquivo_em_dois_envios_simultaneos_entra_uma_vez_so()
    {
        var cena = await CriarCenaAsync();
        var arquivo = ArquivoDeTeste.NovoPdf();
        EsperarOsDoisEnvios();

        var respostas = await Task.WhenAll(
            EnviarAsync(cena, arquivo.Formulario()), EnviarAsync(cena, arquivo.Formulario()));

        await ConferirUmSoAsync(respostas, r => r.ConferirProblemaAsync(
            HttpStatusCode.Conflict, Duplicado));
        Assert.Single(await ListarAsync(cena));
    }

    [Fact]
    public async Task Duas_substituicoes_simultaneas_deixam_uma_versao_so()
    {
        var cena = await CriarCenaAsync();
        var anterior = await IdAsync(await EnviarAsync(cena, ArquivoDeTeste.NovoPdf().Formulario()));
        _armazenamento.Arquivos.Clear();
        EsperarOsDoisEnvios();

        var respostas = await Task.WhenAll(
            EnviarAsync(cena, ArquivoDeTeste.NovoPdf().Formulario(), anterior),
            EnviarAsync(cena, ArquivoDeTeste.NovoPdf().Formulario(), anterior));

        await ConferirUmSoAsync(respostas, r => r.ConferirRecusaAsync(
            HttpStatusCode.Conflict, "Conflito", NaoVigente));
        Assert.Equal(2, (await ListarAsync(cena)).Count);
    }

    [Fact]
    public async Task Documento_revogado_durante_o_envio_nao_e_substituido()
    {
        var cena = await CriarCenaAsync();
        var anterior = await IdAsync(await EnviarAsync(cena, ArquivoDeTeste.NovoPdf().Formulario()));
        _armazenamento.Arquivos.Clear();
        _armazenamento.NoEnvio = async _ => Assert.Equal(
            HttpStatusCode.OK,
            (await _api.EnviarAsync(
                HttpMethod.Patch, $"{cena.Endereco}/{anterior}/status", new { status = "Revogado" },
                token: cena.Token)).StatusCode);

        await (await EnviarAsync(cena, ArquivoDeTeste.NovoPdf().Formulario(), anterior))
            .ConferirRecusaAsync(HttpStatusCode.Conflict, "Conflito", NaoVigente);

        Assert.Empty(_armazenamento.Arquivos);
        Assert.Equal("Revogado", await StatusAsync(cena, anterior));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Falha_no_banco_apaga_o_arquivo_ou_ao_menos_registra_o_caminho(bool semLimpeza)
    {
        var cena = await CriarCenaAsync();
        _armazenamento.NoEnvio = _ => ApagarEquipeAsync(cena.Equipe);
        if (semLimpeza)
        {
            _armazenamento.NaExclusao = () => throw new InvalidOperationException("motivo-interno");
        }

        var resposta = await EnviarAsync(cena, ArquivoDeTeste.NovoPdf().Formulario());

        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        if (semLimpeza)
        {
            var caminho = Assert.Single(_armazenamento.Arquivos).Key;
            var linha = await _api.Api.Log.EsperarAsync(
                $"Arquivo sem documento ficou no armazenamento: {caminho}");
            Assert.DoesNotContain("motivo-interno", linha);
        }
        else
        {
            Assert.Empty(_armazenamento.Arquivos);
        }
    }

    /// <summary>
    /// Quem pediu recebe erro nos dois casos. O arquivo fica só se o documento foi mesmo gravado.
    /// </summary>
    [Theory]
    [InlineData(FalhaNoCommit.Momento.Antes, 0)]
    [InlineData(FalhaNoCommit.Momento.Depois, 1)]
    public async Task Conexao_perdida_no_commit_nao_separa_o_arquivo_do_documento(
        FalhaNoCommit.Momento quando, int gravados)
    {
        var cena = await CriarCenaAsync();
        _armazenamento.NoEnvio = _ =>
        {
            _api.Api.Commit.Quando = quando;
            return Task.CompletedTask;
        };

        var resposta = await EnviarAsync(cena, ArquivoDeTeste.NovoPdf().Formulario());

        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        Assert.Equal(FalhaNoCommit.Momento.Nunca, _api.Api.Commit.Quando);
        var documentos = await ListarAsync(cena);
        Assert.Equal(gravados, documentos.Count);
        Assert.Equal(
            documentos.Select(id => $"org/{cena.Empresa.Id}/equipe/{cena.Equipe}/{id}.pdf"),
            _armazenamento.Arquivos.Keys);
    }

    /// <summary>
    /// Sem resposta e sem nada para apagar, o serviço ainda pode terminar o envio. Com uma recusa, não.
    /// </summary>
    [Theory]
    [InlineData("prazo", true)]
    [InlineData("cancelamento", true)]
    [InlineData("recusa", false)]
    public async Task Envio_que_ainda_pode_terminar_deixa_o_caminho_no_log(string falha, bool avisa)
    {
        var cena = await CriarCenaAsync();
        using var desistencia = CancellationTokenSource.CreateLinkedTokenSource(Cancelamento);
        _armazenamento.AntesDeChegar = async pedido =>
        {
            if (falha != "cancelamento")
            {
                throw new ArmazenamentoException(demorou: falha == "prazo");
            }

            await desistencia.CancelAsync();
            await Task.Delay(TimeSpan.FromSeconds(10), pedido);
        };

        var envio = _api.EnviarAsync(
            HttpMethod.Post, cena.Endereco, ArquivoDeTeste.NovoPdf().Formulario(), token: cena.Token,
            cancelamento: desistencia.Token);

        if (falha == "cancelamento")
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => envio);
        }
        else
        {
            await envio;
        }

        var aviso = "Arquivo sem documento pode aparecer no armazenamento: "
            + $"org/{cena.Empresa.Id}/equipe/{cena.Equipe}/";
        if (avisa)
        {
            Assert.Matches("/[0-9a-f-]{36}\\.pdf$", await _api.Api.Log.EsperarAsync(aviso));
        }
        else
        {
            Assert.DoesNotContain(
                _api.Api.Log.Linhas, l => l.StartsWith(aviso, StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Envio_cancelado_nao_deixa_arquivo_nem_documento(bool interrompeOEnvio)
    {
        var cena = await CriarCenaAsync();
        using var desistencia = CancellationTokenSource.CreateLinkedTokenSource(Cancelamento);
        var apagou = new TaskCompletionSource();
        _armazenamento.NaExclusao = apagou.SetResult;
        _armazenamento.NoEnvio = async pedido =>
        {
            await desistencia.CancelAsync();
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(10), pedido);
                Assert.Fail("O pedido não foi cancelado.");
            }
            catch (OperationCanceledException) when (!interrompeOEnvio)
            {
                // O arquivo terminou de chegar antes de alguém perceber: quem percebe é a gravação.
            }
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _api.EnviarAsync(
            HttpMethod.Post, cena.Endereco, ArquivoDeTeste.NovoPdf().Formulario(), token: cena.Token,
            cancelamento: desistencia.Token));

        await apagou.Task.WaitAsync(TimeSpan.FromSeconds(10), Cancelamento);
        Assert.True(SpinWait.SpinUntil(
            () => _armazenamento.Arquivos.IsEmpty, TimeSpan.FromSeconds(10)));
        Assert.Empty(await ListarAsync(cena));
    }

    [Theory]
    [InlineData(false, 503)]
    [InlineData(true, 504)]
    public async Task Armazenamento_fora_do_ar_nao_deixa_documento(bool demorou, int status)
    {
        var cena = await CriarCenaAsync();
        _armazenamento.NoEnvio = _ => throw new ArmazenamentoException(demorou);

        var resposta = await EnviarAsync(cena, ArquivoDeTeste.NovoPdf().Formulario());

        Assert.Equal(status, (int)resposta.StatusCode);
        // Sem resposta não quer dizer que o arquivo não chegou.
        Assert.Empty(_armazenamento.Arquivos);
        Assert.Empty(await ListarAsync(cena));
    }

    /// <summary>Segura cada envio até o outro chegar: os dois já passaram pela checagem prévia.</summary>
    private void EsperarOsDoisEnvios()
    {
        var faltam = 2;
        var chegaram = new TaskCompletionSource();
        _armazenamento.NoEnvio = async _ =>
        {
            if (Interlocked.Decrement(ref faltam) == 0)
            {
                chegaram.SetResult();
            }

            await chegaram.Task.WaitAsync(TimeSpan.FromSeconds(10), Cancelamento);
        };
    }

    private async Task ConferirUmSoAsync(
        HttpResponseMessage[] respostas, Func<HttpResponseMessage, Task> conferirRecusa)
    {
        var aceito = await IdAsync(respostas.Single(r => r.StatusCode == HttpStatusCode.Accepted));
        await conferirRecusa(respostas.Single(r => r.StatusCode != HttpStatusCode.Accepted));
        Assert.Contains($"{aceito}", Assert.Single(_armazenamento.Arquivos).Key);
    }

    /// <summary>A gravação seguinte viola a chave estrangeira, que é uma falha sem mensagem prevista.</summary>
    private async Task ApagarEquipeAsync(Guid equipe)
    {
        await using var conexao = await _api.Banco.ConectarAsync(comoDono: true);
        await using var comando = new NpgsqlCommand(
            $"""
            DELETE FROM gestia."MembroEquipe" WHERE "EquipeId" = '{equipe}';
            DELETE FROM gestia."Equipe" WHERE "Id" = '{equipe}';
            """,
            conexao);
        await comando.ExecuteNonQueryAsync(Cancelamento);
    }

    private Task<HttpResponseMessage> EnviarAsync(
        Cena cena, HttpContent formulario, Guid? substitui = null) =>
        _api.EnviarAsync(
            HttpMethod.Post,
            substitui is null ? cena.Endereco : $"{cena.Endereco}/{substitui}/substituir",
            formulario,
            token: cena.Token);

    private static async Task<Guid> IdAsync(HttpResponseMessage resposta) =>
        (await resposta.LerCorpoAsync(HttpStatusCode.Accepted)).GetProperty("id").GetGuid();

    private async Task<List<Guid>> ListarAsync(Cena cena) =>
        [.. (await (await _api.LerAsync(cena.Endereco, cena.Token)).LerCorpoAsync())
            .EnumerateArray().Select(d => d.GetProperty("id").GetGuid())];

    private async Task<string?> StatusAsync(Cena cena, Guid id) =>
        (await (await _api.LerAsync(cena.Endereco, cena.Token)).LerCorpoAsync())
            .EnumerateArray().Single(d => d.GetProperty("id").GetGuid() == id)
            .GetProperty("status").GetString();

    private async Task<Cena> CriarCenaAsync()
    {
        var empresa = await _api.CriarEmpresaAsync();
        var diretor = await empresa.PessoaAsync("Beatriz");
        var equipe = await empresa.EquipeAsync("Compras", (diretor, PapelEquipe.Diretor));
        return new Cena(empresa, diretor, equipe, (await _api.AbrirSessaoAsync(diretor)).Token);
    }

    private sealed record Cena(EmpresaDeTeste Empresa, Usuario Diretor, Guid Equipe, string Token)
    {
        public string Endereco => $"/api/equipes/{Equipe}/documentos";
    }
}
