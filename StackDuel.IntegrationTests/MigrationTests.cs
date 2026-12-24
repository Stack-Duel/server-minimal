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

    [Fact]
    public async Task MigratedDatabase_SeedsEveryProblemStatus()
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(Token);

        await using var command = connection.CreateCommand();
        command.CommandText = "select string_agg(name, ',' order by id) from problem_statuses";

        Assert.Equal("Draft,Published,Archived,Pending,Failed", await command.ExecuteScalarAsync(Token));
    }

    [Theory]
    [InlineData("problem_statuses")]
    [InlineData("problems")]
    [InlineData("tags")]
    [InlineData("problem_tags")]
    public async Task MigratedDatabase_CreatesTheProblemTables(string table)
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(Token);

        await using var command = connection.CreateCommand();
        command.CommandText = $"select to_regclass('public.{table}')::text";

        Assert.Equal(table, await command.ExecuteScalarAsync(Token));
    }
}
