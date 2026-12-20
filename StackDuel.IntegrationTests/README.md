# StackDuel.IntegrationTests

End-to-end tests against the real API and a real Postgres instance. No mocks.

Requires Docker. `PostgresFixture` starts a `postgres:18-alpine` container through Testcontainers,
so the suite fails fast on a machine without a running daemon. Unit tests have no such
requirement, which is why the two suites are separate projects.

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

`HarnessTests` proves the plumbing, not the domain: the migrated database accepts connections, and
the API host boots and routes a request. Nothing asserts on application behaviour yet, because
there is none to assert on.

The project cannot be left with no tests at all. xUnit reports "Zero tests ran" and exit code 8,
which a solution-wide `dotnet test` currently tolerates but should not be relied on.

## Known gaps

`Program` is internal because `StackDuel.Server` uses top-level statements. It is reachable here
through the `InternalsVisibleTo` item in `StackDuel.Server.csproj`, which names this assembly. A
rename of this project must update that item.

The API serves a hardcoded `sampleTodos` array and reads nothing from the database. Real endpoint
tests belong here once it does.
