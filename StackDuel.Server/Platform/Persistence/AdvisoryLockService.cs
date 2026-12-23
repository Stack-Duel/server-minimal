using Dapper;
using StackDuel.Kernel.Domain;

namespace StackDuel.Server.Platform.Persistence;

internal sealed class AdvisoryLockService(IDbSession session, IUnitOfWork unitOfWork) : IAdvisoryLockService
{
    private const int UserScopedLockNamespace = 837264;
    private const int LockWaitTimeoutSeconds = 15;

    public async Task AcquireUserScopedLockAsync(Guid key, CancellationToken cancellationToken = default)
    {
        var connection = await RequireTransactedConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(
            "select pg_advisory_xact_lock(@lockNamespace, hashtext(@key))",
            new { lockNamespace = UserScopedLockNamespace, key = key.ToString() },
            session.Transaction,
            LockWaitTimeoutSeconds
        );
    }

    public async Task AcquireLockAsync(string lockNamespace, Guid key, CancellationToken cancellationToken = default)
    {
        var connection = await RequireTransactedConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(
            "select pg_advisory_xact_lock(hashtext(@lockNamespace), hashtext(@key))",
            new { lockNamespace, key = key.ToString() },
            session.Transaction,
            LockWaitTimeoutSeconds
        );
    }

    public async Task<T> RunExclusiveAsync<T>(
        string lockNamespace,
        Guid key,
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default
    )
    {
        await using ITransactionScope transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        await AcquireLockAsync(lockNamespace, key, cancellationToken);

        T result = await action(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return result;
    }

    private async Task<System.Data.Common.DbConnection> RequireTransactedConnectionAsync(
        CancellationToken cancellationToken
    )
    {
        if (session.Transaction is null)
        {
            throw new InvalidOperationException(
                "Transaction-scoped advisory locks require an active transaction. Call BeginTransactionAsync first, or use RunExclusiveAsync."
            );
        }

        return await session.GetConnectionAsync(cancellationToken);
    }
}
