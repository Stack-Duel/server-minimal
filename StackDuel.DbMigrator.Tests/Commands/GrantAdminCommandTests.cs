using StackDuel.DbMigrator.Commands;
using StackDuel.DbMigrator.Infrastructure;

namespace StackDuel.DbMigrator.Tests.Commands;

[Collection(ConsoleTestCollection.Name)]
public sealed class GrantAdminCommandTests(MigratorFixture postgres) : IDisposable
{
    private const string HasAuditLogPermission = """
        select exists (
            select 1
            from users
            join user_groups on user_groups.user_id = users.id
            join group_roles on group_roles.group_id = user_groups.group_id
            join role_permissions on role_permissions.role_id = group_roles.role_id
            join permissions on permissions.id = role_permissions.permission_id
            where users.username = 'dylan'
              and permissions.code = 'audit-log:read:admin'
        )
        """;

    private const string AuditEntries = """
        select string_agg(concat_ws(' ', actor_username, action, users.username), ',')
        from audit_log_entries
        join users on users.id::text = target_id
        """;

    private readonly ConsoleScope _console = new();

    [Fact]
    public async Task GrantAdmin_GivesTheUserAdminPermissionsAndRecordsIt()
    {
        string database = await MigratedDatabaseAsync();

        int exitCode = await RunAsync(database, "dylan");

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.Equal(true, await MigratorFixture.ScalarAsync(database, HasAuditLogPermission));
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
