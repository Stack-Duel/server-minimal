using System.Data;
using Npgsql;

namespace StackDuel.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public sealed class MigrationTests(PostgresFixture postgres)
{
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task MigratedDatabase_AcceptsConnections()
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);

        await connection.OpenAsync(Token);

        Assert.Equal(ConnectionState.Open, connection.State);
    }

    [Fact]
    public async Task MigratedDatabase_CreatesTheUsersTable()
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(Token);

        await using var command = connection.CreateCommand();
        command.CommandText = "select to_regclass('public.users')::text";

        Assert.Equal("users", await command.ExecuteScalarAsync(Token));
    }
}
