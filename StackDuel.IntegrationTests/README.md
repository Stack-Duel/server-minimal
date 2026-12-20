# StackDuel.IntegrationTests

End-to-end coverage for the API, with database-backed tests against Postgres and isolated profile
API tests that use a test authentication handler. The profile API tests do not start Postgres.

Postgres-backed tests require Docker. `PostgresFixture` starts a `postgres:18-alpine` container
through Testcontainers. The isolated profile API tests need no database. Unit tests have no
container requirement, which is why they live in separate projects.

## Running

```bash
dotnet test StackDuel.IntegrationTests/StackDuel.IntegrationTests.csproj
```

Expect the first run of a session to take roughly 20 seconds while the Postgres image is pulled
and started. Later runs reuse the cached image.

## How a test is wired

The container starts once per assembly, not per test. `IntegrationTestCollection` declares the
collection fixture, and every test class opts in with `[Collection(IntegrationTestCollection.Name)]`
and takes `PostgresFixture` as a constructor parameter.

`StackDuelApiFactory` is a `WebApplicationFactory<Program>` that boots the real `StackDuel.Server`
pipeline and overrides `ConnectionStrings:DefaultConnection` with the container's connection
string.

```csharp
[Collection(IntegrationTestCollection.Name)]
public sealed class HarnessTests(PostgresFixture postgres) : IDisposable
{
    private readonly StackDuelApiFactory _factory = new(postgres);

    [Fact]
    public async Task ApiHost_ServesRequests()
    {
        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(
            "/not-a-route",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    public void Dispose() => _factory.Dispose();
}
```

Pass `TestContext.Current.CancellationToken` to every async call. xUnit v3 uses it to cancel a test
that overruns rather than hanging the run.

## Test isolation

The container is shared, so tests see each other's writes. Isolate by wrapping each test in a
transaction that rolls back, or by truncating the tables a test touches. Do not start a container
per test: startup dominates the runtime.

## Schema

`PostgresFixture.InitializeAsync` starts the container and then applies the `schema` and
`reference` groups through `StackDuel.DbMigrator`, the same `DatabaseUpgrader` a deploy runs. A
failing migration throws and fails the whole collection, so a broken script shows up here before it
reaches an environment.

Both groups are currently empty, so the database starts bare and the migration step is a no-op. It
is wired up so that the first script to land is covered without touching this project.

Seed groups (`dev`, `e2e`) are deliberately not applied. Tests should insert exactly the rows they
assert on, so a change to sample data cannot break an unrelated test.

## What is covered

`HarnessTests` covers database and host plumbing. `ProfileEndpointTests` covers current profile-route
authentication and input validation behavior. These tests don't claim persisted profile behavior.

## Known gaps

`Program` is internal because `StackDuel.Server` uses top-level statements. It is reachable here
through the `InternalsVisibleTo` item in `StackDuel.Server.csproj`, which names this assembly. A
rename of this project must update that item.

The API has not connected profile persistence to the database yet. Database-backed profile behavior
tests can be added when persistence is implemented.

## Profile API tests

`ProfileEndpointTests` exercises the authentication and validation paths for the profile route
scaffolds using `ProfileApiFactory`. Profile persistence is not wired yet, so valid requests reach
the handler and receive its not-implemented result. Run this class without starting Docker:

```bash
dotnet test StackDuel.IntegrationTests/StackDuel.IntegrationTests.csproj --filter-class StackDuel.IntegrationTests.Users.ProfileEndpointTests
```
