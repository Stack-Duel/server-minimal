using System.Data.Common;
using StackDuel.Kernel.Domain;

namespace StackDuel.Server.Platform.Persistence;

internal sealed class DbTransactionScope(DbSession session, DbTransaction transaction) : ITransactionScope
{
    private bool _completed;

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_completed, this);

        await transaction.CommitAsync(cancellationToken);
        _completed = true;
    }

    public async ValueTask DisposeAsync()
    {
        if (!_completed)
            await transaction.RollbackAsync();

        _completed = true;
        session.ReleaseTransaction();
        await transaction.DisposeAsync();
    }
}
