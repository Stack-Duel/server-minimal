# server-minimal

StackDuel API, background jobs, and database tooling. .NET 11, published native AOT, deployed to
Azure Container Apps.

## Projects

| Project                      | What it is                                                                                      |
| ---------------------------- | ----------------------------------------------------------------------------------------------- |
| `StackDuel.Server`           | The API. Minimal APIs, AOT published.                                                           |
| `StackDuel.Kernel`           | Domain primitives: aggregates, entities, repository and unit-of-work contracts.                 |
| `StackDuel.Jobs`             | One AOT console app holding every background job. See [workflows](.github/workflows/README.md). |
| `StackDuel.DbMigrator`       | Schema, reference data, and seeding CLI. See [its README](StackDuel.DbMigrator/README.md).      |
| `StackDuel.TestCommon`       | Shared test helpers, including `SutProvider`. See [its README](StackDuel.TestCommon/README.md). |
| `StackDuel.Kernel.Tests`     | Tests for the domain primitives.                                                                |
| `StackDuel.Server.Tests`     | Unit tests mirroring `StackDuel.Server/Features/`.                                              |
| `StackDuel.Jobs.Tests`       | Job registration and job behaviour.                                                             |
| `StackDuel.IntegrationTests` | API tests against real Postgres. See [its README](StackDuel.IntegrationTests/README.md).        |

## Getting started

```bash
dotnet tool restore
dotnet restore Server.slnx
dotnet build Server.slnx
```

Point the migrator at a local database, bring the schema up, then run the API:

```bash
dotnet user-secrets --project StackDuel.DbMigrator set "ConnectionStrings:DefaultConnection" "Host=localhost;Database=stackduel;Username=postgres;Password=postgres"
dotnet run --project StackDuel.DbMigrator -- migrate --create-database
dotnet run --project StackDuel.Server
```

The API validates Auth0 access tokens. Configure the Auth0 tenant domain and API audience with
User Secrets before running the server:

```bash
dotnet user-secrets --project StackDuel.Server set "Auth0:Domain" "your-tenant.us.auth0.com"
dotnet user-secrets --project StackDuel.Server set "Auth0:Audience" "https://your-api-identifier"
```

The audience is the Identifier configured for the API in Auth0. In deployed environments, supply
the same values as `Auth0__Domain` and `Auth0__Audience`. The Auth0 domain should be the tenant
host name without the `https://` prefix.

The API currently has a fixed-window limit of 60 requests per minute per authenticated `sub` or
anonymous client IP. This limiter is in-process for each API replica. Configure the allowed browser
origins under `Cors:AllowedOrigins` (or `Cors__AllowedOrigins__0`, etc. in deployment); local
development allows `http://localhost:3000`, and other environments have no CORS origins by default.
Unexpected exceptions return generic Problem Details responses while the server logs the exception.
The security header middleware uses the package's default policy.

Set `APPLICATIONINSIGHTS_CONNECTION_STRING` to send requests, database calls, logs and exceptions to
Application Insights. Nothing is sent when it is empty. At most five requests per second are recorded,
and query strings are removed.

## API contract

The server generates its OpenAPI contract at `contracts/openapi/stackduel-api.json` during build.
This file is the machine-readable API contract; changes to routes or request and response types
update it.

## Request handling

Commands, queries, domain events, and result contracts live in `StackDuel.Kernel`. Mediator
generates message dispatch and handler registrations at compile time for Native AOT. Handlers
return typed result values, which the HTTP layer maps to standard responses.

## Testing

```bash
dotnet test Server.slnx
```

Tests run on [Microsoft.Testing.Platform](https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-intro)
rather than VSTest, selected by `global.json`. Each test project is its own executable, so
`./StackDuel.Kernel.Tests/bin/Release/net11.0/StackDuel.Kernel.Tests` runs that suite directly with no
SDK involvement.

Unit tests need nothing beyond the SDK. Integration tests need Docker.

Writing a test with auto-mocked dependencies is covered in
[StackDuel.TestCommon](StackDuel.TestCommon/README.md). Container and
`WebApplicationFactory` wiring is covered in
[StackDuel.IntegrationTests](StackDuel.IntegrationTests/README.md).

CI discovers test projects by globbing `*Tests/*.csproj` at the repository root. A test project
named anything else is skipped silently, and the build still passes.

## Packages

Central package management is on. Versions live in `Directory.Packages.props`, and a
`PackageReference` carrying its own `Version` fails restore with `NU1008`.

Use `dotnet add package <id>`, which writes the `PackageVersion` centrally and leaves a bare
reference in the project. Project templates do not do this: `dotnet new` copies static content and
never sees `Directory.Packages.props`, so a scaffolded test project needs its version lifted out
by hand.

One version is pinned deliberately and will break if bumped carelessly:

- `NSubstitute` is held below 6.0.0 by AutoFixture 4.18.1.

### Coverage

Coverage comes from the `dotnet-coverage` tool in `dotnet-tools.json`, which wraps the whole test
run and writes one report:

```bash
dotnet build Server.slnx --configuration Release
dotnet dotnet-coverage collect "dotnet test Server.slnx --configuration Release --no-build" -f xml -o coverage.xml
```

### Coverage percentage

The threshold is not set in this repository. SonarCloud enforces it through the quality gate on
the project, under Quality Gates, where the default condition is coverage on new code below 80
percent. `sonar.qualitygate.wait` is set to `true` in `SonarQube.Analysis.xml`, so the workflow
blocks until SonarCloud reports the gate result and fails the check when the gate fails.

### Sonar Setup

No secret is required. The workflow uses secretless analysis: `SonarSource/sonarqube-auth-action`
exchanges the GitHub OIDC token for a SonarCloud token that lives 30 minutes and is scoped to
this project, then exports it as `SONAR_TOKEN` for the scanner steps. That is why the job
declares `id-token: write`.

Three things must be true before the first run:

1. A SonarCloud organization admin enables Administration, Organization settings, Analysis,
   Enable secretless analysis for GitHub Actions.
2. The SonarQube Cloud GitHub App is installed and this repository is bound to the project.
   Pull request comments come from that app, not from the workflow.
3. `SonarSource/sonarqube-auth-action` is added to the repository Actions allowlist, since
   only GitHub-owned actions and an approved list of third-party actions can run here.

Confirm the project key and organization in `.github/workflows/sonarcloud.yml` match the
SonarCloud project.

Secretless analysis does not cover pull requests from forks, which cannot use OIDC. The job
skips those rather than failing. A long-lived `SONAR_TOKEN` secret would not help: fork
pull requests cannot read secrets either.

## Formatting

CI runs `dotnet csharpier check .` before the build and fails on any difference. Run
`dotnet csharpier format .` before pushing. Builds use `-warnaserror`, and `.editorconfig`
promotes several style rules to errors, including explicit types over `var` for built-in types.

## Deployment

Build, scan, push, and deploy are described in [.github/workflows/README.md](.github/workflows/README.md).
