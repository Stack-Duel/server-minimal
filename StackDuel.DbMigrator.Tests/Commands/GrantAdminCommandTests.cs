using StackDuel.DbMigrator.Commands;
using StackDuel.DbMigrator.Infrastructure;

namespace StackDuel.DbMigrator.Tests.Commands;

[Collection(ConsoleTestCollection.Name)]
public sealed class GrantAdminCommandTests(MigratorFixture postgres) : IDisposable
{
    private readonly ConsoleScope _console = new();

    [Fact]
    public async Task GrantAdmin_FailsForAnUnknownUser()
    {
        string database = await postgres.CreateDatabaseAsync();
        await ConsoleScope.RunAsync(MigrateCommand.Create(), "--connection", database);

        int exitCode = await ConsoleScope.RunAsync(GrantAdminCommand.Create(), "nobody", "--connection", database);

        Assert.Equal(UpgradeRunner.Failure, exitCode);
        Assert.Contains("No user found with username 'nobody'.", _console.Output, StringComparison.Ordinal);
    }

    public void Dispose() => _console.Dispose();
}
