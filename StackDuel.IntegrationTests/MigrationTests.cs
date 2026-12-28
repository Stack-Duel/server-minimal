using Npgsql;

namespace StackDuel.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public sealed class MigrationTests(PostgresFixture postgres)
{
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task MigratedDatabase_SeedsEveryProblemStatus()
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(Token);

        await using var command = connection.CreateCommand();
        command.CommandText = "select string_agg(name, ',' order by id) from problem_statuses";

        Assert.Equal("Draft,Published,Archived,Pending,Failed", await command.ExecuteScalarAsync(Token));
    }
}
