using StackDuel.DbMigrator.Commands;
using StackDuel.DbMigrator.Infrastructure;

namespace StackDuel.DbMigrator.Tests.Commands;

[Collection(ConsoleTestCollection.Name)]
public sealed class GrantAdminCommandTests(MigratorFixture postgres) : IDisposable
{
    private const string UserGroups = """
        select string_agg(groups.name, ',')
        from users
        join user_groups on user_groups.user_id = users.id
        join groups on groups.id = user_groups.group_id
        where users.username = 'dylan'
        """;

    private const string AuditEntries = """
        select string_agg(concat_ws(' ', actor_username, action, users.username), ',')
        from audit_log_entries
        join users on users.id::text = target_id
        """;

    private readonly ConsoleScope _console = new();

    [Fact]
    public async Task GrantAdmin_AddsTheUserToTheAdminGroupAndRecordsIt()
    {
        string database = await MigratedDatabaseAsync();

        int exitCode = await RunAsync(database, "dylan");

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.Equal("admin", await MigratorFixture.ScalarAsync(database, UserGroups));
        Assert.Equal(
            "cli:data user.groups.admin-granted dylan",
            await MigratorFixture.ScalarAsync(database, AuditEntries)
        );
    }

    [Fact]
    public async Task GrantAdmin_ChangesNothingForAnExistingAdmin()
    {
        string database = await MigratedDatabaseAsync();
        await RunAsync(database, "dylan");

        int exitCode = await RunAsync(database, "dylan");

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.Contains("already in the admin group", _console.Output, StringComparison.Ordinal);
        Assert.Equal(1L, await MigratorFixture.ScalarAsync(database, "select count(*) from audit_log_entries"));
    }

    [Fact]
    public async Task GrantAdmin_FailsWhenTheAdminGroupIsMissing()
    {
        string database = await MigratedDatabaseAsync();
        await MigratorFixture.ExecuteAsync(database, "delete from groups where name = 'admin'");

        int exitCode = await RunAsync(database, "dylan");

        Assert.Equal(UpgradeRunner.Failure, exitCode);
        Assert.Contains("The 'admin' group does not exist.", _console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GrantAdmin_FailsForAnUnknownUser()
    {
        string database = await MigratedDatabaseAsync();

        int exitCode = await RunAsync(database, "nobody");

        Assert.Equal(UpgradeRunner.Failure, exitCode);
        Assert.Contains("No user found with username 'nobody'.", _console.Output, StringComparison.Ordinal);
    }

    public void Dispose() => _console.Dispose();

    private static Task<int> RunAsync(string database, string username) =>
        ConsoleScope.RunAsync(GrantAdminCommand.Create(), username, "--connection", database);

    private async Task<string> MigratedDatabaseAsync()
    {
        string database = await postgres.CreateDatabaseAsync();
        await ConsoleScope.RunAsync(MigrateCommand.Create(), "--connection", database);
        await MigratorFixture.ExecuteAsync(
            database,
            "insert into users (id, sub, username) values (gen_random_uuid(), 'auth0|dylan', 'dylan')"
        );

        return database;
    }
}
