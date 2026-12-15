using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BudgetManager.Infrastructure.Tests.Fixtures;

internal sealed class InterceptedTransactions : DbTransactionInterceptor
{
    public List<(IsolationLevel IsolationLevel, CancellationToken CancellationToken)> Starts { get; } = [];
    public int Commits { get; private set; }
    public int Rollbacks { get; private set; }

    public override ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
        DbConnection connection, TransactionStartingEventData eventData, InterceptionResult<DbTransaction> result,
        CancellationToken cancellationToken = default)
    {
        Starts.Add((eventData.IsolationLevel, cancellationToken));
        DbTransaction transaction = new SimulatedTransaction(connection, eventData.IsolationLevel, this);
        return ValueTask.FromResult(InterceptionResult<DbTransaction>.SuppressWithResult(transaction));
    }

    private sealed class SimulatedTransaction(
        DbConnection connection, IsolationLevel isolationLevel, InterceptedTransactions interceptor) : DbTransaction
    {
        public override IsolationLevel IsolationLevel => isolationLevel;
        protected override DbConnection DbConnection => connection;

        public override void Commit() => interceptor.Commits++;

        public override void Rollback() => interceptor.Rollbacks++;
    }
}
