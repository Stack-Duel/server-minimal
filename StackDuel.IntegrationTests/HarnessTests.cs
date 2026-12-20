using System.Data;
using System.Net;
using Npgsql;

namespace StackDuel.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public sealed class HarnessTests(PostgresFixture postgres) : IDisposable
{
    private readonly StackDuelApiFactory _factory = new(postgres);

    [Fact]
    public async Task MigratedDatabase_AcceptsConnections()
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);

        await connection.OpenAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ConnectionState.Open, connection.State);
    }

    [Fact]
    public async Task ApiHost_ServesRequests()
    {
        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/not-a-route", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    public void Dispose() => _factory.Dispose();
}
