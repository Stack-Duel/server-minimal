using System.Data;
using System.Data.Common;
using StackDuel.Kernel.Domain;

namespace StackDuel.Server.Platform.Persistence;

internal sealed class DbSession(IDbConnectionFactory connectionFactory) : IDbSession, IUnitOfWork, IAsyncDisposable
{
    private DbConnection? _connection;
    private bool _disposed;

    public DbTransaction? Transaction { get; private set; }

    public async ValueTask<DbConnection> GetConnectionAsync(CancellationToken cancellationToken = default) =>
        _connection ??= await connectionFactory.OpenAsync(cancellationToken);

    public async Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (Transaction is not null)
            throw new InvalidOperationException("A transaction is already active on this session.");

        DbConnection connection = await GetConnectionAsync(cancellationToken);
        Transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        return new DbTransactionScope(this, Transaction);
    }

    internal void ReleaseTransaction() => Transaction = null;

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;

        if (Transaction is not null)
            await Transaction.DisposeAsync();

        if (_connection is not null)
            await _connection.DisposeAsync();
    }
}
