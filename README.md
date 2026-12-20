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
| `StackDuel.Kernel.Tests`      | Tests for the domain primitives.                                                                |
| `StackDuel.Server.Tests`      | Unit tests mirroring `StackDuel.Server/Features/`.                                              |
| `StackDuel.Jobs.Tests`        | Job registration and job behaviour.                                                             |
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

## Code quality

SonarCloud analyses every pull request and every push to master via
`.github/workflows/sonarcloud.yml`. Analysis settings live in `SonarQube.Analysis.xml` at the
repository root, which the scanner reads through its `/s:` flag.

Two values cannot live in that file and stay on the command line in the workflow, because the
scanner rejects them when they appear in the settings file:

- `/k:` the project key
- `/o:` the organization

Everything else belongs in `SonarQube.Analysis.xml`: exclusions, coverage report paths, and the
quality gate wait.

### Coverage

Coverage comes from the `dotnet-coverage` tool in `dotnet-tools.json`, which wraps the whole test
run and writes one report:

```bash
dotnet build Server.slnx --configuration Release
dotnet dotnet-coverage collect "dotnet test Server.slnx --configuration Release --no-build" -f xml -o coverage.xml
```

That produces Visual Studio coverage XML, which `sonar.cs.vscoveragexml.reportsPaths` consumes. No
coverage package is referenced by any test project; the tool instruments the test processes from
outside.

### Coverage percentage

The threshold is not set in this repository. SonarCloud enforces it through the quality gate on
the project, under Quality Gates, where the default condition is coverage on new code below 80
percent. `sonar.qualitygate.wait` is set to `true` in `SonarQube.Analysis.xml`, so the workflow
blocks until SonarCloud reports the gate result and fails the check when the gate fails.

### Setup still required

Add a `SONAR_TOKEN` repository secret from SonarCloud. Confirm the project key and organization in
`.github/workflows/sonarcloud.yml` match the SonarCloud project before the first run.

## Formatting

CI runs `dotnet csharpier check .` before the build and fails on any difference. Run
`dotnet csharpier format .` before pushing. Builds use `-warnaserror`, and `.editorconfig`
promotes several style rules to errors, including explicit types over `var` for built-in types.

## Deployment

Build, scan, push, and deploy are described in [.github/workflows/README.md](.github/workflows/README.md).
