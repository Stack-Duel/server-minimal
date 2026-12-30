using StackDuel.DbMigrator.Commands;
using StackDuel.DbMigrator.Infrastructure;

namespace StackDuel.DbMigrator.Tests.Commands;

[Collection(ConsoleTestCollection.Name)]
public sealed class SeedCommandTests(MigratorFixture postgres) : IDisposable
{
    private readonly ConsoleScope _console = new();

    [Fact]
    public async Task Seed_AppliesTheLocalSampleData()
    {
        string database = await postgres.CreateDatabaseAsync();
        await ConsoleScope.RunAsync(MigrateCommand.Create(), "--connection", database);

        int exitCode = await RunAsync(database, "--dev");

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.Equal(
            1L,
            await MigratorFixture.ScalarAsync(database, "select count(*) from problems where slug = 'hello-world'")
        );
    }

    [Fact]
    public async Task Seed_DryRunLeavesTheDatabaseAlone()
    {
        string database = await postgres.CreateDatabaseAsync();

        int exitCode = await RunAsync(database, "--dev", "--e2e", "--dry-run");

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.Contains("SampleProblems.sql", _console.Output, StringComparison.Ordinal);
        Assert.False(await MigratorFixture.TableExistsAsync(database, "dbup_dev_journal"));
    }

    [Fact]
    public async Task Seed_AsksWhatToSeedWhenNothingIsPicked()
    {
        int exitCode = await RunAsync(postgres.MissingDatabase());

        Assert.Equal(UpgradeRunner.Failure, exitCode);
        Assert.Contains("--dev, --e2e, or both", _console.Output, StringComparison.Ordinal);
    }

    public void Dispose() => _console.Dispose();

    private static Task<int> RunAsync(string database, params string[] args) =>
        ConsoleScope.RunAsync(SeedCommand.Create(), ["--connection", database, .. args]);
}
