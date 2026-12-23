using Dapper;
using Microsoft.Extensions.DependencyInjection;
using StackDuel.IntegrationTests.Users;
using StackDuel.Kernel.Domain;
using StackDuel.Server.Platform.Persistence;

namespace StackDuel.IntegrationTests.Persistence;

[Collection(IntegrationTestCollection.Name)]
public sealed class TransactionScopeTests(PostgresFixture postgres) : IDisposable
{
    private readonly ApiFactory _factory = new(postgres);
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task CommittedWork_IsVisibleAfterwards()
    {
        string sub = $"auth0|tx-commit-{Guid.CreateVersion7()}";

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var session = scope.ServiceProvider.GetRequiredService<IDbSession>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            await using var transaction = await unitOfWork.BeginTransactionAsync(Token);
            await InsertAsync(session, sub, "tx_commit");
            await transaction.CommitAsync(Token);
        }

        Assert.NotNull(await UserDatabase.FindAsync(postgres, sub, Token));
    }

    [Fact]
    public async Task UncommittedWork_RollsBackWhenTheScopeIsDisposed()
    {
        string sub = $"auth0|tx-rollback-{Guid.CreateVersion7()}";

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var session = scope.ServiceProvider.GetRequiredService<IDbSession>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            await using var transaction = await unitOfWork.BeginTransactionAsync(Token);
            await InsertAsync(session, sub, "tx_rollback");
        }

        Assert.Null(await UserDatabase.FindAsync(postgres, sub, Token));
    }

    [Fact]
    public async Task Work_RollsBackWhenTheBodyThrows()
    {
        string sub = $"auth0|tx-throw-{Guid.CreateVersion7()}";

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            var session = scope.ServiceProvider.GetRequiredService<IDbSession>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            await using var transaction = await unitOfWork.BeginTransactionAsync(Token);
            await InsertAsync(session, sub, "tx_throw");

            throw new InvalidOperationException("boom");
        });

        Assert.Null(await UserDatabase.FindAsync(postgres, sub, Token));
    }

    [Fact]
    public async Task CommittingTwice_IsRejected()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await using var transaction = await unitOfWork.BeginTransactionAsync(Token);
        await transaction.CommitAsync(Token);

        await Assert.ThrowsAsync<ObjectDisposedException>(() => transaction.CommitAsync(Token));
    }

    [Fact]
    public async Task OpeningASecondTransaction_IsRejected()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await using var transaction = await unitOfWork.BeginTransactionAsync(Token);

        await Assert.ThrowsAsync<InvalidOperationException>(() => unitOfWork.BeginTransactionAsync(Token));
    }

    [Fact]
    public async Task ReleasedScope_AllowsANewTransactionOnTheSameSession()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await using (var first = await unitOfWork.BeginTransactionAsync(Token))
        {
            await first.CommitAsync(Token);
        }

        await using var second = await unitOfWork.BeginTransactionAsync(Token);

        Assert.NotNull(second);
    }

    private static async Task InsertAsync(IDbSession session, string sub, string username)
    {
        var connection = await session.GetConnectionAsync(Token);

        await connection.ExecuteAsync(
            "insert into users (id, sub, username, created_at, is_private) values (@id, @sub, @username, now(), false)",
            new
            {
                id = Guid.CreateVersion7(),
                sub,
                username,
            },
            session.Transaction
        );
    }

    public void Dispose() => _factory.Dispose();
}
