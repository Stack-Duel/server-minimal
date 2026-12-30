using StackDuel.DbMigrator.Commands;
using StackDuel.DbMigrator.Infrastructure;

namespace StackDuel.DbMigrator.Tests.Commands;

[Collection(ConsoleTestCollection.Name)]
public sealed class MigrateCommandTests(MigratorFixture postgres) : IDisposable
{
    private readonly ConsoleScope _console = new();

    [Fact]
    public async Task Migrate_AppliesTheSchemaAndReferenceData()
    {
        string database = await postgres.CreateDatabaseAsync();

        int exitCode = await RunAsync(database);

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.Contains("Applied", _console.Output, StringComparison.Ordinal);
        Assert.Equal(5L, await MigratorFixture.ScalarAsync(database, "select count(*) from problem_statuses"));
    }

    [Theory]
    [InlineData("default-user", 6L)]
    [InlineData("admin", 16L)]
    public async Task Migrate_GivesEachGroupItsPermissionsOnce(string group, long permissions)
    {
        string database = await postgres.CreateDatabaseAsync();
        await RunAsync(database);

        int exitCode = await RunAsync(database);

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.Equal(
            permissions,
            await MigratorFixture.ScalarAsync(
                database,
                $"""
                select count(*)
                from groups
                join group_roles on group_roles.group_id = groups.id
                join role_permissions on role_permissions.role_id = group_roles.role_id
                where groups.name = '{group}'
                """
            )
        );
    }

    [Fact]
    public async Task Migrate_LimitsTheRunToTheRequestedGroups()
    {
        string database = await postgres.CreateDatabaseAsync();

        int exitCode = await RunAsync(database, "--groups", "schema");

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.Equal(0L, await MigratorFixture.ScalarAsync(database, "select count(*) from problem_statuses"));
    }

    [Fact]
    public async Task Migrate_HasNothingToApplyTheSecondTime()
    {
        string database = await postgres.CreateDatabaseAsync();
        await RunAsync(database, "--groups", "schema");

        int exitCode = await RunAsync(database, "--groups", "schema");

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.Contains("Already up to date.", _console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Migrate_DryRunListsScriptsWithoutApplyingThem()
    {
        string database = await postgres.CreateDatabaseAsync();

        int exitCode = await RunAsync(database, "--dry-run");

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.Contains("CreateUsersTable.sql", _console.Output, StringComparison.Ordinal);
        Assert.Contains("repeatable", _console.Output, StringComparison.Ordinal);
        Assert.Contains("Nothing was applied.", _console.Output, StringComparison.Ordinal);
        Assert.False(await MigratorFixture.TableExistsAsync(database, "users"));
    }

    [Fact]
    public async Task Migrate_CreatesAMissingDatabaseWhenAsked()
    {
        string database = postgres.MissingDatabase();

        int exitCode = await RunAsync(database, "--create-database");

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.True(await MigratorFixture.TableExistsAsync(database, "users"));
    }

    [Fact]
    public async Task Migrate_FailsWhenTheDatabaseIsMissing()
    {
        int exitCode = await RunAsync(postgres.MissingDatabase());

        Assert.Equal(UpgradeRunner.Failure, exitCode);
        Assert.Contains("Cannot reach the database:", _console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Migrate_ReportsAFailingScriptAndStopsBeforeTheNextGroup()
    {
        string database = await postgres.CreateDatabaseAsync();
        await MigratorFixture.ExecuteAsync(database, "create table users (id uuid)");

        int exitCode = await RunAsync(database);

        Assert.Equal(UpgradeRunner.Failure, exitCode);
        Assert.Contains("The 'schema' group failed after 0 script(s).", _console.Output, StringComparison.Ordinal);
        Assert.Contains("\"users\" already exists", _console.Output, StringComparison.Ordinal);
        Assert.False(await MigratorFixture.TableExistsAsync(database, "dbup_reference_journal"));
    }

    [Fact]
    public async Task Migrate_WarnsAboutJournaledScriptsThatNoLongerExist()
    {
        string database = await postgres.CreateDatabaseAsync();
        await RunAsync(database);
        await MigratorFixture.ExecuteAsync(
            database,
            "insert into dbup_schema_journal (scriptname, applied) values ('removed.sql', now())"
        );

        int exitCode = await RunAsync(database);

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.Contains("no longer exist in this build", _console.Output, StringComparison.Ordinal);
        Assert.Contains("removed.sql", _console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Migrate_RejectsAGroupItDoesNotOwn()
    {
        string database = await postgres.CreateDatabaseAsync();

        int exitCode = await RunAsync(database, "--groups", "dev");

        Assert.Equal(UpgradeRunner.Failure, exitCode);
        Assert.False(await MigratorFixture.TableExistsAsync(database, "users"));
    }

    public void Dispose() => _console.Dispose();

    private static Task<int> RunAsync(string database, params string[] args) =>
        ConsoleScope.RunAsync(MigrateCommand.Create(), ["--connection", database, .. args]);
}
