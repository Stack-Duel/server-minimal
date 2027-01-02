using PostgresMigrator;

namespace StackDuel.DbMigrator.Tests;

[Collection(ConsoleTestCollection.Name)]
public sealed class ScriptsTests(MigratorFixture postgres) : IDisposable
{
    private readonly ConsoleScope _console = new();

    [Fact]
    public async Task Migrate_GrantsEachGroupItsPermissions()
    {
        string database = await MigratedDatabaseAsync();

        int exitCode = await ConsoleScope.RunAsync("migrate", "--connection", database);

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Equal(
            "admin problem:create,admin problem:manage,default-user submission:create",
            await MigratorFixture.ScalarAsync(
                database,
                """
                select string_agg(concat_ws(' ', groups.name, permissions.code), ',' order by groups.name, permissions.code)
                from groups
                join group_roles on group_roles.group_id = groups.id
                join role_permissions on role_permissions.role_id = group_roles.role_id
                join permissions on permissions.id = role_permissions.permission_id
                """
            )
        );
    }

    [Fact]
    public async Task Migrate_SeedsAuthorizationWithVersion7Ids()
    {
        string database = await MigratedDatabaseAsync();

        Assert.Equal(
            true,
            await MigratorFixture.ScalarAsync(
                database,
                """
                select bool_and(uuid_extract_version(id) = 7)
                from (select id from groups union all select id from roles union all select id from permissions) seeded
                """
            )
        );
    }

    [Fact]
    public async Task Seed_AppliesTheLocalSampleData()
    {
        string database = await MigratedDatabaseAsync();

        int exitCode = await ConsoleScope.RunAsync("seed", "--dev", "--connection", database);

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Equal(
            1L,
            await MigratorFixture.ScalarAsync(database, "select count(*) from problems where slug = 'hello-world'")
        );
    }

    [Fact]
    public async Task Seed_GivesEveryProblemWithInputItsConstraints()
    {
        string database = await MigratedDatabaseAsync();
        await ConsoleScope.RunAsync("seed", "--dev", "--connection", database);

        Assert.Equal(
            "hello-world",
            await MigratorFixture.ScalarAsync(
                database,
                """
                select string_agg(p.slug, ',')
                from problems p
                join problem_versions v on v.problem_id = p.id and v.superseded_at is null
                where not exists (select 1 from problem_constraints c where c.problem_version_id = v.id)
                """
            )
        );
    }

    public void Dispose() => _console.Dispose();

    private async Task<string> MigratedDatabaseAsync()
    {
        string database = await postgres.CreateDatabaseAsync();
        await ConsoleScope.RunAsync("migrate", "--connection", database);

        return database;
    }
}
