using StackDuel.DbMigrator.Commands;
using StackDuel.DbMigrator.Infrastructure;

namespace StackDuel.DbMigrator.Tests.Commands;

[Collection(ConsoleTestCollection.Name)]
public sealed class ResetCommandTests(MigratorFixture postgres) : IDisposable
{
    private readonly ConsoleScope _console = new();

    [Fact]
    public async Task Reset_KeepsEveryTableWithoutForce()
    {
        string database = await postgres.CreateDatabaseAsync();
        await MigratorFixture.ExecuteAsync(database, "create table leftover (id int)");

        int exitCode = await RunAsync(database);

        Assert.Equal(UpgradeRunner.Failure, exitCode);
        Assert.Contains("Pass --force", _console.Output, StringComparison.Ordinal);
        Assert.True(await MigratorFixture.TableExistsAsync(database, "leftover"));
    }

    [Fact]
    public async Task Reset_DropsEverythingAndMigratesWithTheRequestedSeeds()
    {
        string database = await postgres.CreateDatabaseAsync();
        await MigratorFixture.ExecuteAsync(database, "create table leftover (id int)");

        int exitCode = await RunAsync(database, "--force", "--dev", "--e2e");

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.False(await MigratorFixture.TableExistsAsync(database, "leftover"));
        Assert.True(await MigratorFixture.ScalarAsync(database, "select count(*) from problems") is > 0L);
    }

    [Fact]
    public async Task Reset_LeavesSampleDataOutByDefault()
    {
        string database = await postgres.CreateDatabaseAsync();

        int exitCode = await RunAsync(database, "--force");

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.Equal(0L, await MigratorFixture.ScalarAsync(database, "select count(*) from problems"));
    }

    public void Dispose() => _console.Dispose();

    private static Task<int> RunAsync(string database, params string[] args) =>
        ConsoleScope.RunAsync(ResetCommand.Create(), ["--connection", database, .. args]);
}
