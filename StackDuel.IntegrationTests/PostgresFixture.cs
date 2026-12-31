using PostgresMigrator.Migrations;
using StackDuel.DbMigrator;
using Testcontainers.PostgreSql;

namespace StackDuel.IntegrationTests;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18-alpine")
        .WithDatabase("stackduel")
        .WithCleanUp(true)
        .Build();

    public string ConnectionString => _container.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();

        Migrate();
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    private void Migrate()
    {
        DatabaseUpgrader upgrader = new(ConnectionString, new SilentUpgradeLog());

        foreach (var group in StackDuelMigrator.Scripts.Migrated)
        {
            var result = upgrader.Upgrade(group);

            if (!result.Succeeded)
            {
                throw new InvalidOperationException($"Migrating the '{group.Name}' group failed.", result.Error);
            }
        }
    }
}
