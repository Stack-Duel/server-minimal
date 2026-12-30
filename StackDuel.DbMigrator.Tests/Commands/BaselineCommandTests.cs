using StackDuel.DbMigrator.Commands;
using StackDuel.DbMigrator.Infrastructure;

namespace StackDuel.DbMigrator.Tests.Commands;

[Collection(ConsoleTestCollection.Name)]
public sealed class BaselineCommandTests(MigratorFixture postgres) : IDisposable
{
    private const string JournaledScripts = "select count(*) from dbup_schema_journal";

    private readonly ConsoleScope _console = new();

    [Fact]
    public async Task Baseline_JournalsPendingScriptsWithoutRunningThem()
    {
        string database = await postgres.CreateDatabaseAsync();

        int exitCode = await RunAsync(database, "--yes");

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.True(await MigratorFixture.ScalarAsync(database, JournaledScripts) is > 0L);
        Assert.False(await MigratorFixture.TableExistsAsync(database, "users"));
        Assert.Contains("reference: nothing pending.", _console.Output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("y", UpgradeRunner.Success, true)]
    [InlineData("n", UpgradeRunner.Failure, false)]
    public async Task Baseline_FollowsTheAnswerToItsPrompt(string answer, int expectedExitCode, bool isJournaled)
    {
        string database = await postgres.CreateDatabaseAsync();
        _console.Answer(answer);

        int exitCode = await RunAsync(database, "--groups", "schema");

        Assert.Equal(expectedExitCode, exitCode);
        Assert.Equal(isJournaled, await MigratorFixture.TableExistsAsync(database, "dbup_schema_journal"));
    }

    [Fact]
    public async Task Baseline_FailsWhenTheDatabaseIsMissing()
    {
        int exitCode = await RunAsync(postgres.MissingDatabase(), "--yes");

        Assert.Equal(UpgradeRunner.Failure, exitCode);
        Assert.Contains("Cannot reach the database:", _console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Baseline_RejectsAnUnknownGroup()
    {
        int exitCode = await RunAsync(postgres.MissingDatabase(), "--yes", "--groups", "nope");

        Assert.Equal(UpgradeRunner.Failure, exitCode);
        Assert.Contains("Unknown group 'nope'.", _console.Output, StringComparison.Ordinal);
    }

    public void Dispose() => _console.Dispose();

    private static Task<int> RunAsync(string database, params string[] args) =>
        ConsoleScope.RunAsync(BaselineCommand.Create(), ["--connection", database, .. args]);
}
