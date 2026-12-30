using System.Net;
using Npgsql;
using StackDuel.Server.Features.Languages.Contracts;

namespace StackDuel.IntegrationTests.Languages;

[Collection(IntegrationTestCollection.Name)]
public sealed class LanguagesEndpointTests(PostgresFixture postgres) : IDisposable
{
    private readonly ApiFactory _factory = new(postgres);
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task ListsActiveLanguagesByName_WithoutAToken()
    {
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/api/v1/languages", Token);
        var languages = await response.Content.ReadFromJsonAsync<List<LanguageDetail>>(Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["C++", "Java", "JavaScript", "Python"], languages!.Select(language => language.Name));
        Assert.All(languages!, language => Assert.NotEmpty(language.Versions));
    }

    [Theory]
    [InlineData("python", "3.15", "3.14", "3.13", "3.12")]
    [InlineData("java", "27", "25", "21")]
    public async Task ListsVersionsNewestFirst(string slug, params string[] versions)
    {
        using var client = _factory.AnonymousClient();

        var languages = await client.GetFromJsonAsync<List<LanguageDetail>>("/api/v1/languages", Token);

        Assert.Equal(versions, languages!.Single(language => language.Slug == slug).Versions);
    }

    [Fact]
    public async Task ComparesVersionsAsNumbers()
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(Token);
        await using var insert = connection.CreateCommand();
        insert.CommandText = "insert into language_versions values (3, '3.9')";
        await insert.ExecuteNonQueryAsync(Token);
        using var client = _factory.AnonymousClient();

        var languages = await client.GetFromJsonAsync<List<LanguageDetail>>("/api/v1/languages", Token);

        await using var delete = connection.CreateCommand();
        delete.CommandText = "delete from language_versions where language_id = 3 and version = '3.9'";
        await delete.ExecuteNonQueryAsync(Token);
        Assert.Equal(
            ["3.15", "3.14", "3.13", "3.12", "3.9"],
            languages!.Single(language => language.Slug == "python").Versions
        );
    }

    public void Dispose() => _factory.Dispose();
}
