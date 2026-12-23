using Microsoft.Extensions.DependencyInjection;
using StackDuel.Kernel.Domain;

namespace StackDuel.IntegrationTests.Persistence;

[Collection(IntegrationTestCollection.Name)]
public sealed class AdvisoryLockTests(PostgresFixture postgres) : IDisposable
{
    private readonly ApiFactory _factory = new(postgres);
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task AcquireLock_IsRejectedOutsideATransaction()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var locks = scope.ServiceProvider.GetRequiredService<IAdvisoryLockService>();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            locks.AcquireLockAsync("test-namespace", Guid.CreateVersion7(), Token)
        );

        Assert.Contains("active transaction", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AcquireUserScopedLock_IsRejectedOutsideATransaction()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var locks = scope.ServiceProvider.GetRequiredService<IAdvisoryLockService>();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            locks.AcquireUserScopedLockAsync(Guid.CreateVersion7(), Token)
        );
    }

    [Fact]
    public async Task AcquireLock_SucceedsInsideATransaction()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var locks = scope.ServiceProvider.GetRequiredService<IAdvisoryLockService>();

        await using var transaction = await unitOfWork.BeginTransactionAsync(Token);

        await locks.AcquireLockAsync("test-namespace", Guid.CreateVersion7(), Token);
        await transaction.CommitAsync(Token);
    }

    [Fact]
    public async Task RunExclusive_CommitsTheWorkAndReturnsItsResult()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var locks = scope.ServiceProvider.GetRequiredService<IAdvisoryLockService>();

        int result = await locks.RunExclusiveAsync(
            "test-namespace",
            Guid.CreateVersion7(),
            _ => Task.FromResult(42),
            Token
        );

        Assert.Equal(42, result);
    }

    [Fact]
    public async Task RunExclusive_PropagatesFailuresAndReleasesTheTransaction()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var locks = scope.ServiceProvider.GetRequiredService<IAdvisoryLockService>();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            locks.RunExclusiveAsync<int>(
                "test-namespace",
                Guid.CreateVersion7(),
                _ => throw new InvalidOperationException("boom"),
                Token
            )
        );

        await using var transaction = await unitOfWork.BeginTransactionAsync(Token);

        Assert.NotNull(transaction);
    }

    public void Dispose() => _factory.Dispose();
}
