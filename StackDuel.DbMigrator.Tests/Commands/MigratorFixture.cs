using Npgsql;
using Testcontainers.PostgreSql;

namespace StackDuel.DbMigrator.Tests.Commands;

public sealed class MigratorFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18-alpine")
        .WithCleanUp(true)
        .Build();

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    public string MissingDatabase() =>
        new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = $"test_{Guid.NewGuid():N}",
            Pooling = false,
        }.ConnectionString;

    public async Task<string> CreateDatabaseAsync()
    {
        string connectionString = MissingDatabase();
        string name = new NpgsqlConnectionStringBuilder(connectionString).Database!;

        await ExecuteAsync(_container.GetConnectionString(), $"create database {name}");

        return connectionString;
    }

    public static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using NpgsqlConnection connection = new(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using NpgsqlCommand command = new(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    public static async Task<object?> ScalarAsync(string connectionString, string sql)
    {
        await using NpgsqlConnection connection = new(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using NpgsqlCommand command = new(sql, connection);

        return await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
    }

    public static async Task<bool> TableExistsAsync(string connectionString, string table) =>
        await ScalarAsync(connectionString, $"select to_regclass('public.{table}') is not null") is true;
}
