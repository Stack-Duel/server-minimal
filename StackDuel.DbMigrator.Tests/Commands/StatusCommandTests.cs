using StackDuel.DbMigrator.Commands;
using StackDuel.DbMigrator.Infrastructure;

namespace StackDuel.DbMigrator.Tests.Commands;

[Collection(ConsoleTestCollection.Name)]
public sealed class StatusCommandTests(MigratorFixture postgres) : IDisposable
{
    private readonly ConsoleScope _console = new();

    [Fact]
    public async Task Status_ShowsTheNextPendingScript()
    {
        string database = await postgres.CreateDatabaseAsync();

        int exitCode = await RunAsync(database);

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.Contains("202612220000_CreateUsersTable.sql", _console.Output, StringComparison.Ordinal);
        Assert.Contains("repeatable only", _console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Status_ShowsAMigratedGroupAsUpToDate()
    {
        string database = await postgres.CreateDatabaseAsync();
        await ConsoleScope.RunAsync(MigrateCommand.Create(), "--connection", database);

        int exitCode = await RunAsync(database, "--groups", "schema");

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.Contains("up to date", _console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Status_ListsJournaledScriptsMissingFromTheBuild()
    {
        string database = await postgres.CreateDatabaseAsync();
        await ConsoleScope.RunAsync(MigrateCommand.Create(), "--connection", database);
        await MigratorFixture.ExecuteAsync(
            database,
            "insert into dbup_schema_journal (scriptname, applied) values ('removed.sql', now())"
        );

        await RunAsync(database);

        Assert.Contains("missing from this build: removed.sql", _console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Status_FailsWhenTheDatabaseIsMissing()
    {
        int exitCode = await RunAsync(postgres.MissingDatabase());

        Assert.Equal(UpgradeRunner.Failure, exitCode);
        Assert.Contains("Cannot reach the database:", _console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Status_RejectsAnUnknownGroup()
    {
        int exitCode = await RunAsync(postgres.MissingDatabase(), "--groups", "nope");

        Assert.Equal(UpgradeRunner.Failure, exitCode);
        Assert.Contains("Unknown group 'nope'.", _console.Output, StringComparison.Ordinal);
    }

    public void Dispose() => _console.Dispose();

    private static Task<int> RunAsync(string database, params string[] args) =>
        ConsoleScope.RunAsync(StatusCommand.Create(), ["--connection", database, .. args]);
}
