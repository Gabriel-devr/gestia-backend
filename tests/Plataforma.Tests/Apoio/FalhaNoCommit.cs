using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Plataforma.Tests.Apoio;

/// <summary>Perde a conexão no próximo commit, antes ou depois de o banco confirmar.</summary>
public sealed class FalhaNoCommit : DbTransactionInterceptor
{
    public enum Momento
    {
        Nunca,
        Antes,
        Depois,
    }

    public Momento Quando { get; set; }

    public override ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction,
        TransactionEventData eventData,
        InterceptionResult result,
        CancellationToken cancellationToken = default)
    {
        Falhar(Momento.Antes);
        return ValueTask.FromResult(result);
    }

    public override Task TransactionCommittedAsync(
        DbTransaction transaction,
        TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Falhar(Momento.Depois);
        return Task.CompletedTask;
    }

    private void Falhar(Momento agora)
    {
        if (Quando == agora)
        {
            Quando = Momento.Nunca;
            throw new IOException("A conexão caiu.");
        }
    }
}
