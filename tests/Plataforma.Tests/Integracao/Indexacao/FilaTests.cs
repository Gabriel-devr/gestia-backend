using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Plataforma.Application.Documentos;
using Plataforma.Application.Indexacao;
using Plataforma.Domain.Documentos;
using Plataforma.Domain.Organizacoes;
using Plataforma.Tests.Apoio;
using NaFila = Plataforma.Tests.Apoio.ApiDeIndexacao.NaFila;

namespace Plataforma.Tests.Integracao.Indexacao;

/// <summary>O que acontece com o documento na fila em cada desfecho da indexação.</summary>
public sealed class FilaTests(ApiDeIndexacao api) : IClassFixture<ApiDeIndexacao>, IAsyncLifetime
{
    private const string NaoTerminou = "A indexação não terminou. Envie o arquivo de novo.";
    private const string SemResposta =
        "O serviço de IA não respondeu a tempo. Envie o arquivo de novo.";
    private const string ForaDoAr =
        "A indexação está fora do ar por um problema nosso. Envie o arquivo de novo mais tarde.";

    private const StatusIndexacao Pendente = StatusIndexacao.Pendente;
    private const StatusIndexacao Processando = StatusIndexacao.Processando;
    private const StatusIndexacao Indexado = StatusIndexacao.Indexado;
    private const StatusIndexacao Erro = StatusIndexacao.Erro;

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await api.ReiniciarAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Fila_vazia_ou_so_com_documento_que_espera_nao_tem_trabalho()
    {
        var worker = api.NovoWorker();
        Assert.False(await worker.ExecutarAsync(Cancelamento));

        await api.EnfileirarAsync(idade: TimeSpan.FromMinutes(-1));

        Assert.False(await worker.ExecutarAsync(Cancelamento));
    }

    [Fact]
    public async Task Pega_o_mais_antigo_de_qualquer_empresa_e_grava_tudo()
    {
        var novo = await api.EnfileirarAsync();
        var antigo = await api.EnfileirarAsync(idade: TimeSpan.FromMinutes(5));

        Assert.True(await api.NovoWorker().ExecutarAsync(Cancelamento));

        await novo.ConferirAsync(Pendente, 0, TimeSpan.Zero);
        await antigo.ConferirAsync(Indexado, 1);
        var documento = await antigo.LerAsync();
        Assert.Equal(2, documento.TotalPaginas);
        Assert.InRange(
            documento.IndexadoEm!.Value,
            api.Relogio.GetUtcNow().AddSeconds(-30), api.Relogio.GetUtcNow());
        await using var escopo = api.Banco.Abrir(antigo.EmpresaId);
        var trechos = await escopo.Banco.TrechosDocumento.OrderBy(t => t.Ordem)
            .Select(t => new { t.Ordem, t.Pagina, t.Secao, t.EhTitulo, t.EquipeId, t.Conteudo })
            .ToListAsync(Cancelamento);
        Assert.Equal(
            [(1, 1, "seção 1", true), (2, 1, "seção 1", false), (3, 2, "seção 2", true),
                (4, 2, "seção 2", false)],
            trechos.Select(t => (t.Ordem, t.Pagina, t.Secao, t.EhTitulo)));
        Assert.All(trechos, t => Assert.Equal(antigo.EquipeId, t.EquipeId));
        Assert.Equal(
            "Sem prazo definido no pedido, o fornecedor entrega o material em até 15 dias.",
            trechos[1].Conteudo);
        var bloco = await escopo.Banco.BlocosBusca.SingleAsync(Cancelamento);
        Assert.Equal((1, 4), (bloco.OrdemInicial, bloco.OrdemFinal));
        Assert.Equal(string.Join('\n', trechos.Select(t => t.Conteudo)), bloco.Conteudo);
        Assert.Equal(Exemplos.Vetor(1), bloco.Embedding);
        Assert.Equal(("Norma de entrega", bloco.Conteudo), Assert.Single(api.Api.Ia.Textos));
        Assert.Equal(
            ["Qual é o prazo de entrega?", "Quem aprova o aditivo?"],
            await escopo.Banco.PerguntasSugeridas.Select(p => p.Pergunta).Order()
                .ToListAsync(Cancelamento));
        // Os passos da indexação não são decisão de ninguém.
        Assert.False(await escopo.Banco.LogsAuditoria.AnyAsync(
            l => l.EntidadeId == antigo.Id
                && l.Acao == Domain.Auditoria.AcaoAuditoria.Alterou, Cancelamento));
    }

    /// <summary>A suspensão corta o acesso das pessoas. Reativada, a empresa acha o documento pronto.</summary>
    [Fact]
    public async Task Documento_de_empresa_suspensa_segue_na_fila()
    {
        var item = await api.EnfileirarAsync();
        await api.MudarComoAsync(item.EmpresaId, async b =>
            (await b.Organizacoes.SingleAsync(Cancelamento)).AlterarStatus(StatusOrganizacao.Suspensa));

        Assert.True(await api.NovoWorker().ExecutarAsync(Cancelamento));

        await item.ConferirAsync(Indexado, 1);
    }

    [Fact]
    public async Task Docx_tambem_e_indexado()
    {
        var item = await api.EnfileirarAsync(
            DocxDeTeste.Criar(
                DocxDeTeste.Titulo("Prazo") + DocxDeTeste.Paragrafo("São 15 dias úteis.")),
            FormatoDeArquivo.Docx);

        await api.NovoWorker().ExecutarAsync(Cancelamento);

        await item.ConferirAsync(Indexado, 1);
        Assert.Equal((2, 1, 2), await item.ContarAsync());
    }

    public static TheoryData<string, FormatoDeArquivo, byte[], string> Recusados => new()
    {
        {
            "corrompido", FormatoDeArquivo.Pdf, ArquivoDeTeste.NovoPdf().Conteudo,
            "Não foi possível extrair o texto do arquivo."
        },
        {
            "digitalizado", FormatoDeArquivo.Pdf, PdfDeTeste.Criar([]),
            "O arquivo não tem texto para extrair. PDFs digitalizados ainda não são aceitos."
        },
        {
            "docx vazio", FormatoDeArquivo.Docx, DocxDeTeste.Criar(""),
            "O arquivo não tem texto para extrair."
        },
        {
            "docx que cresce", FormatoDeArquivo.Docx,
            DocxDeTeste.Empacotar("<x/>", ("word/fundo.bin", s =>
            {
                for (var i = 0; i < 101; i++)
                {
                    s.Write(new byte[1024 * 1024]);
                }
            })),
            "O arquivo é grande demais para ser indexado. Divida-o em partes menores."
        },
    };

    [Theory]
    [MemberData(nameof(Recusados), DisableDiscoveryEnumeration = true)]
    public async Task Arquivo_que_nao_serve_vira_erro_na_hora(
        string caso, FormatoDeArquivo formato, byte[] conteudo, string motivo)
    {
        TestContext.Current.TestOutputHelper?.WriteLine(caso);
        var item = await api.EnfileirarAsync(conteudo, formato);

        await api.NovoWorker().ExecutarAsync(Cancelamento);

        await item.ConferirAsync(Erro, 1, erro: motivo);
        Assert.Empty(api.Api.Ia.Textos);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Copia_do_arquivo_no_disco_some_no_fim(bool valido)
    {
        await api.EnfileirarAsync(valido ? null : ArquivoDeTeste.NovoPdf().Conteudo);
        string[] copias = [];
        api.Api.Armazenamento.NoDownload = _ =>
        {
            copias = Directory.GetFiles(Path.GetTempPath(), "gestia-*.tmp");
            return Task.CompletedTask;
        };

        await api.NovoWorker().ExecutarAsync(Cancelamento);

        // Outra classe de teste pode estar indexando ao mesmo tempo.
        Assert.NotEmpty(copias);
        Assert.True(
            SpinWait.SpinUntil(() => !copias.Any(File.Exists), TimeSpan.FromSeconds(10)),
            "Sobrou uma cópia no disco.");
    }

    [Fact]
    public async Task Documento_sem_arquivo_vira_erro_na_hora()
    {
        var item = await api.EnfileirarAsync();
        api.Api.Armazenamento.Arquivos.Clear();

        await api.NovoWorker().ExecutarAsync(Cancelamento);

        await item.ConferirAsync(
            Erro, 1, erro: "O arquivo deste documento não está disponível. Envie o arquivo de novo.");
    }

    [Fact]
    public async Task Cota_devolve_a_tentativa_e_para_a_fila_cada_vez_por_mais_tempo()
    {
        var item = await api.EnfileirarAsync(idade: TimeSpan.FromMinutes(1));
        var outro = await api.EnfileirarAsync();
        var worker = api.NovoWorker();
        Falhar(MotivoDaIa.Indisponivel);

        Assert.True(await worker.ExecutarAsync(Cancelamento));

        await item.ConferirAsync(Pendente, 0, TimeSpan.FromMinutes(1));
        Assert.False(await worker.ExecutarAsync(Cancelamento));
        await outro.ConferirAsync(Pendente, 0, TimeSpan.Zero);

        api.Relogio.Adiantar(TimeSpan.FromMinutes(1));
        Assert.True(await worker.ExecutarAsync(Cancelamento));
        await outro.ConferirAsync(Pendente, 0, TimeSpan.FromMinutes(2));

        // A cota voltou: os dois entram, e a próxima recusa volta a esperar 1 minuto.
        api.Api.Ia.NoEmbedding = null;
        api.Relogio.Adiantar(TimeSpan.FromMinutes(2));
        Assert.True(await worker.ExecutarAsync(Cancelamento));
        Assert.True(await worker.ExecutarAsync(Cancelamento));
        await item.ConferirAsync(Indexado, 1);
        await outro.ConferirAsync(Indexado, 1);
        var terceiro = await api.EnfileirarAsync();
        Falhar(MotivoDaIa.Indisponivel);
        await worker.ExecutarAsync(Cancelamento);
        await terceiro.ConferirAsync(Pendente, 0, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Demora_atrasa_so_o_documento_e_a_fila_segue()
    {
        var item = await api.EnfileirarAsync(idade: TimeSpan.FromMinutes(1));
        var outro = await api.EnfileirarAsync();
        var worker = api.NovoWorker();
        Falhar(MotivoDaIa.TempoEsgotado);

        await worker.ExecutarAsync(Cancelamento);
        api.Api.Ia.NoEmbedding = null;
        Assert.True(await worker.ExecutarAsync(Cancelamento));

        await item.ConferirAsync(Pendente, 0, TimeSpan.FromMinutes(15));
        await outro.ConferirAsync(Indexado, 1);
    }

    [Fact]
    public async Task Chave_invalida_para_a_fila_sem_gastar_tentativa_e_ela_anda_quando_a_chave_volta()
    {
        var item = await api.EnfileirarAsync(idade: TimeSpan.FromMinutes(1));
        var outro = await api.EnfileirarAsync();
        var worker = api.NovoWorker();
        Falhar(MotivoDaIa.Configuracao);

        for (var i = 0; i < 6; i++)
        {
            Assert.True(await worker.ExecutarAsync(Cancelamento));
            Assert.False(await worker.ExecutarAsync(Cancelamento));
            api.Relogio.Adiantar(TimeSpan.FromMinutes(5));
        }

        Assert.Equal((Pendente, 0), await SituacaoAsync(item));
        Assert.Equal((Pendente, 0), await SituacaoAsync(outro));
        Assert.Contains(api.Api.Log.Linhas, l => l.StartsWith("O serviço de IA recusou a chave"));

        api.Api.Ia.NoEmbedding = null;
        Assert.True(await worker.ExecutarAsync(Cancelamento));
        Assert.True(await worker.ExecutarAsync(Cancelamento));
        await item.ConferirAsync(Indexado, 1);
        await outro.ConferirAsync(Indexado, 1);
    }

    [Theory]
    [InlineData(MotivoDaIa.Indisponivel, 72, SemResposta)]
    [InlineData(MotivoDaIa.TempoEsgotado, 72, SemResposta)]
    [InlineData(MotivoDaIa.Configuracao, 1, ForaDoAr)]
    public async Task Recusa_da_ia_so_vira_erro_depois_do_prazo_contado_do_envio(
        MotivoDaIa motivo, int horas, string mensagem)
    {
        var prazo = TimeSpan.FromHours(horas);
        var vencido = await api.EnfileirarAsync(idade: prazo + TimeSpan.FromMinutes(1));
        Falhar(motivo);
        await api.NovoWorker().ExecutarAsync(Cancelamento);
        await vencido.ConferirAsync(Erro, 1, erro: mensagem);

        var noPrazo = await api.EnfileirarAsync(idade: prazo - TimeSpan.FromMinutes(1));
        await api.NovoWorker().ExecutarAsync(Cancelamento);
        Assert.Equal((Pendente, 0), await SituacaoAsync(noPrazo));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Outra_falha_gasta_a_tentativa_ate_a_quinta(bool peloArmazenamento)
    {
        var item = await api.EnfileirarAsync();
        var worker = api.NovoWorker();
        if (peloArmazenamento)
        {
            api.Api.Armazenamento.NoDownload = _ => throw new ArmazenamentoException(demorou: true);
        }
        else
        {
            Falhar(MotivoDaIa.PedidoRecusado);
        }

        foreach (var (tentativa, minutos) in new[] { (1, 1), (2, 5), (3, 15), (4, 30) })
        {
            Assert.True(await worker.ExecutarAsync(Cancelamento));
            await item.ConferirAsync(Pendente, tentativa, TimeSpan.FromMinutes(minutos));
            Assert.False(await worker.ExecutarAsync(Cancelamento));
            api.Relogio.Adiantar(TimeSpan.FromMinutes(minutos));
        }

        Assert.True(await worker.ExecutarAsync(Cancelamento));
        await item.ConferirAsync(Erro, 5, erro: NaoTerminou);
    }

    [Fact]
    public async Task Falha_inesperada_nao_leva_texto_do_documento_para_o_log()
    {
        await api.EnfileirarAsync();
        api.Api.Ia.NoEmbedding = (_, _) => throw new InvalidOperationException("trecho sigiloso");

        await api.NovoWorker().ExecutarAsync(Cancelamento);

        Assert.Contains(api.Api.Log.Linhas, l => l.Contains("InvalidOperationException"));
        Assert.DoesNotContain(
            api.Api.Log.Linhas,
            l => l.Contains("sigiloso") || l.Contains("fornecedor entrega o material"));
    }

    [Fact]
    public async Task Recusa_passageira_nao_deixa_o_documento_sem_perguntas()
    {
        var item = await api.EnfileirarAsync();
        api.Api.Ia.NoLlm = _ => api.Api.Ia.Pedidos.Count == 1
            ? throw new IaException(MotivoDaIa.Indisponivel)
            : Task.FromResult(IaFalsa.DuasPerguntas);

        Assert.True(await api.NovoWorker().ExecutarAsync(Cancelamento));

        Assert.Equal(2, (await item.ContarAsync()).Perguntas);
        Assert.Equal(2, api.Api.Ia.Pedidos.Count);
    }

    [Theory]
    [InlineData(MotivoDaIa.Indisponivel)]
    [InlineData(MotivoDaIa.TempoEsgotado)]
    [InlineData(MotivoDaIa.Configuracao)]
    [InlineData(MotivoDaIa.PedidoRecusado)]
    [InlineData(MotivoDaIa.RespostaInvalida)]
    public async Task Sem_as_perguntas_o_documento_e_indexado_do_mesmo_jeito(MotivoDaIa motivo)
    {
        var item = await api.EnfileirarAsync();
        api.Api.Ia.NoLlm = _ => throw new IaException(motivo);

        await api.NovoWorker().ExecutarAsync(Cancelamento);

        await item.ConferirAsync(Indexado, 1);
        Assert.Equal((4, 1, 0), await item.ContarAsync());
    }

    /// <summary>Uma queda não registra nada: fica a reserva, até vencer.</summary>
    [Fact]
    public async Task Processo_morto_no_meio_e_retomado_quando_a_reserva_vence()
    {
        var item = await api.EnfileirarAsync();
        await MorrerIndexandoAsync(item);
        var worker = api.NovoWorker();

        Assert.False(await worker.ExecutarAsync(Cancelamento));
        await item.ConferirAsync(Processando, 1, Reserva.Duracao);
        api.Relogio.Adiantar(Reserva.Duracao);

        Assert.True(await worker.ExecutarAsync(Cancelamento));
        await item.ConferirAsync(Indexado, 2);
    }

    [Fact]
    public async Task Documento_que_derruba_o_processo_para_na_quinta_queda()
    {
        var item = await api.EnfileirarAsync();
        for (var i = 0; i < 5; i++)
        {
            await MorrerIndexandoAsync(item);
            api.Relogio.Adiantar(Reserva.Duracao);
        }

        Assert.False(await api.NovoWorker().ExecutarAsync(Cancelamento));

        await item.ConferirAsync(Erro, 5, erro: NaoTerminou);
    }

    [Fact]
    public async Task Dois_workers_ao_mesmo_tempo_nao_pegam_o_mesmo_documento()
    {
        var item = await api.EnfileirarAsync(idade: TimeSpan.FromMinutes(1));
        var outro = await api.EnfileirarAsync();
        var juntos = new TaskCompletionSource();
        api.Api.Ia.NoEmbedding = async (posicao, cancelamento) =>
        {
            if (posicao == 2)
            {
                juntos.SetResult();
            }

            await juntos.Task.WaitAsync(TimeSpan.FromSeconds(10), cancelamento);
        };

        var fizeram = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(_ => api.NovoWorker().ExecutarAsync(Cancelamento)));

        Assert.Equal(2, fizeram.Count(f => f));
        await item.ConferirAsync(Indexado, 1);
        await outro.ConferirAsync(Indexado, 1);
    }

    [Fact]
    public async Task Documento_travado_por_outro_worker_e_pulado_sem_espera()
    {
        var item = await api.EnfileirarAsync();
        await using var outro = api.Banco.Abrir(item.EmpresaId);
        await using var transacao = await outro.Banco.Database.BeginTransactionAsync(Cancelamento);
        await outro.Banco.Documentos.Where(d => d.Id == item.Id).ExecuteUpdateAsync(
            s => s.SetProperty(d => d.StatusIndexacao, Processando), Cancelamento);

        Assert.False(await api.NovoWorker().ExecutarAsync(Cancelamento));
    }

    /// <summary>O primeiro ficou lento, perdeu a vez e volta quando o segundo já terminou.</summary>
    [Theory]
    [InlineData("vetor")]
    [InlineData("falha")]
    [InlineData("perguntas")]
    public async Task Quem_perdeu_a_reserva_descarta_o_trabalho(string momento)
    {
        var item = await api.EnfileirarAsync();
        var perdeu = false;
        api.Api.Ia.NoEmbedding = async (_, cancelamento) =>
        {
            if (momento != "perguntas" && await PerderAsync(cancelamento) && momento == "falha")
            {
                throw new IaException(MotivoDaIa.PedidoRecusado);
            }
        };
        api.Api.Ia.NoLlm = async cancelamento =>
        {
            await PerderAsync(cancelamento);
            return IaFalsa.DuasPerguntas;
        };

        async Task<bool> PerderAsync(CancellationToken cancelamento)
        {
            if (perdeu)
            {
                return false;
            }

            perdeu = true;
            api.Relogio.Adiantar(Reserva.Duracao);
            return await api.NovoWorker().ExecutarAsync(cancelamento);
        }

        Assert.True(await api.NovoWorker().ExecutarAsync(Cancelamento));

        await item.ConferirAsync(Indexado, 2);
        Assert.Equal((4, 1, 2), await item.ContarAsync());
        Assert.Contains(
            $"Documento {item.Id} já era de outra reserva. O trabalho foi descartado.",
            api.Api.Log.Linhas);
    }

    [Fact]
    public async Task Reserva_e_renovada_durante_um_documento_longo()
    {
        var item = await api.EnfileirarAsync(LongoEmBlocos(5));
        var outro = api.NovoWorker();
        api.Api.Ia.NoEmbedding = async (_, cancelamento) =>
        {
            // São 20 minutos ao todo, o dobro da reserva.
            api.Relogio.Adiantar(TimeSpan.FromMinutes(4));
            Assert.False(await outro.ExecutarAsync(cancelamento));
        };

        await api.NovoWorker().ExecutarAsync(Cancelamento);

        Assert.InRange(api.Api.Ia.Textos.Count, 5, 7);
        await item.ConferirAsync(Indexado, 1);
    }

    [Theory]
    [InlineData(StatusDocumento.Revogado)]
    [InlineData(StatusDocumento.Substituido)]
    public async Task Documento_que_deixa_de_valer_no_meio_termina_indexado_com_o_status_novo(
        StatusDocumento status)
    {
        var item = await api.EnfileirarAsync();
        api.Api.Ia.NoEmbedding = async (_, cancelamento) =>
        {
            await using var escopo = api.Banco.Abrir(item.EmpresaId);
            await escopo.Banco.Documentos.Where(d => d.Id == item.Id).ExecuteUpdateAsync(
                s => s.SetProperty(d => d.Status, status), cancelamento);
        };

        await api.NovoWorker().ExecutarAsync(Cancelamento);

        await item.ConferirAsync(Indexado, 1);
        Assert.Equal(status, (await item.LerAsync()).Status);
    }

    [Theory]
    [InlineData("baixando")]
    [InlineData("vetor")]
    [InlineData("perguntas")]
    public async Task Parada_da_api_devolve_o_documento_sem_gastar_tentativa(string momento)
    {
        var item = await api.EnfileirarAsync();
        using var parada = new CancellationTokenSource();
        async Task PararAsync(CancellationToken cancelamento)
        {
            await parada.CancelAsync();
            cancelamento.ThrowIfCancellationRequested();
        }

        switch (momento)
        {
            case "baixando":
                api.Api.Armazenamento.NoDownload = PararAsync;
                break;
            case "vetor":
                api.Api.Ia.NoEmbedding = (_, cancelamento) => PararAsync(cancelamento);
                break;
            default:
                api.Api.Ia.NoLlm = async cancelamento =>
                {
                    await PararAsync(cancelamento);
                    return "";
                };
                break;
        }

        await api.NovoWorker().ExecutarAsync(parada.Token);

        await item.ConferirAsync(Pendente, 0, TimeSpan.Zero);
        Assert.Equal((0, 0, 0), await item.ContarAsync());
        api.Api.Ia.Reiniciar();
        api.Api.Armazenamento.NoDownload = null;
        Assert.True(await api.NovoWorker().ExecutarAsync(Cancelamento));
        await item.ConferirAsync(Indexado, 1);
    }

    /// <summary>A conexão cai no fim. Se o banco confirmou, o trabalho vale e não é refeito.</summary>
    [Theory]
    [InlineData(FalhaNoCommit.Momento.Antes, Pendente)]
    [InlineData(FalhaNoCommit.Momento.Depois, Indexado)]
    public async Task Queda_na_gravacao_final_deixa_tudo_ou_nada(
        FalhaNoCommit.Momento quando, StatusIndexacao status)
    {
        var item = await api.EnfileirarAsync();
        api.Api.Ia.NoLlm = _ =>
        {
            api.Api.Commit.Quando = quando;
            return Task.FromResult(IaFalsa.DuasPerguntas);
        };

        await api.NovoWorker().ExecutarAsync(Cancelamento);

        Assert.Equal((status, 1), await SituacaoAsync(item));
        Assert.Equal(status == Indexado ? (4, 1, 2) : (0, 0, 0), await item.ContarAsync());
    }

    private async Task<(StatusIndexacao, int)> SituacaoAsync(NaFila item)
    {
        var documento = await item.LerAsync();
        return (documento.StatusIndexacao, documento.TentativasIndexacao);
    }

    /// <summary>Pega o documento e some, como um processo encerrado à força.</summary>
    private async Task MorrerIndexandoAsync(NaFila item)
    {
        await using var escopo = api.Api.Services.CreateAsyncScope();
        var reserva = await escopo.ServiceProvider.GetRequiredService<IFilaDeIndexacao>().PegarAsync(Cancelamento);
        Assert.Equal(item.Id, reserva?.DocumentoId);
    }

    private void Falhar(MotivoDaIa motivo) =>
        api.Api.Ia.NoEmbedding = (_, _) => throw new IaException(motivo);

    private static byte[] LongoEmBlocos(int blocos) => PdfDeTeste.Criar(
        [.. Enumerable.Range(1, blocos).Select(b => Enumerable.Range(1, 38)
            .Select(l => PdfDeTeste.Paragrafo(
                $"Item {b}.{l} do procedimento, que descreve uma etapa do recebimento de material.")
                with
            { Espaco = 19 })
            .ToArray())]);
}
