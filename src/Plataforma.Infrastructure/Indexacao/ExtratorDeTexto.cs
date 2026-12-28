using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Plataforma.Application.Indexacao;
using Plataforma.Domain.Documentos;

namespace Plataforma.Infrastructure.Indexacao;

internal sealed partial class ExtratorDeTexto(
    IEnumerable<ILeitorDeArquivo> leitores,
    IOptions<OpcoesIndexacao> opcoes,
    ILogger<ExtratorDeTexto> log) : IExtratorDeTexto
{
    public async Task<TextoExtraido> ExtrairAsync(
        FormatoDeArquivo formato, Stream arquivo, CancellationToken cancelamento)
    {
        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(cancelamento);
        prazo.CancelAfter(opcoes.Value.TempoDeExtracao);
        var coletor = new ColetorDeParagrafos(opcoes.Value, prazo.Token);
        // Uma thread só dela: as bibliotecas são síncronas e não aceitam cancelamento.
        var leitura = Task.Factory.StartNew(
            () => Ler(formato, arquivo, coletor),
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);
        try
        {
            return await leitura.WaitAsync(prazo.Token);
        }
        catch (OperationCanceledException) when (!cancelamento.IsCancellationRequested)
        {
            // Se a biblioteca travou, a thread fica para trás com o arquivo, e a fila segue sem ela.
            PassouDoPrazo(opcoes.Value.TempoDeExtracao);
            throw ArquivoRecusadoException.Demorado();
        }
    }

    private TextoExtraido Ler(
        FormatoDeArquivo formato, Stream arquivo, ColetorDeParagrafos coletor)
    {
        using (arquivo)
        {
            try
            {
                leitores.First(l => l.Formato == formato).Ler(arquivo, coletor);
                return coletor.Texto;
            }
            catch (Exception erro) when (
                erro is not (ArquivoRecusadoException or OperationCanceledException or OutOfMemoryException))
            {
                // Sem a mensagem, que pode trazer texto do documento.
                NaoLeu(erro.GetType().Name);
                throw ArquivoRecusadoException.Ilegivel();
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "A leitura do arquivo falhou: {Tipo}.")]
    private partial void NaoLeu(string tipo);

    [LoggerMessage(
        Level = LogLevel.Error, Message = "A leitura do arquivo passou de {Prazo} e foi abandonada.")]
    private partial void PassouDoPrazo(TimeSpan prazo);
}
