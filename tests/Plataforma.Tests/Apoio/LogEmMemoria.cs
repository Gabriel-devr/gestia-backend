using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Plataforma.Tests.Apoio;

public sealed class LogEmMemoria : ILoggerProvider
{
    private readonly ConcurrentQueue<string> _linhas = new();

    /// <summary>Linhas de todas as categorias, já filtradas pelo nível configurado.</summary>
    public IReadOnlyCollection<string> Linhas => _linhas;

    /// <summary>
    /// Espera a linha aparecer: a API a grava depois de responder, e o teste pode chegar antes.
    /// </summary>
    public async Task<string> EsperarAsync(string comeco, int pular = 0)
    {
        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        prazo.CancelAfter(TimeSpan.FromSeconds(10));
        while (true)
        {
            var linha = _linhas
                .Where(l => l.StartsWith(comeco, StringComparison.Ordinal))
                .Skip(pular)
                .FirstOrDefault();
            if (linha is not null)
            {
                return linha;
            }

            await Task.Delay(10, prazo.Token);
        }
    }

    public ILogger CreateLogger(string categoryName) => new Registrador(_linhas);

    public void Dispose()
    {
    }

    private sealed class Registrador(ConcurrentQueue<string> linhas) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            linhas.Enqueue(exception is null
                ? formatter(state, null)
                : $"{formatter(state, exception)}\n{exception}");
    }
}
