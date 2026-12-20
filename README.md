# server-minimal

StackDuel API, background jobs, and database tooling. Built for .NET 11 with published native AOT support.

| Project                      | What it is                                                                                      |
| ---------------------------- | ----------------------------------------------------------------------------------------------- |
| `StackDuel.Server`           | The API. Minimal APIs, AOT published.                                                           |
| `StackDuel.Kernel`           | Domain primitives: aggregates, entities, repository and unit-of-work contracts.                 |
| `StackDuel.Features`         | Feature implementations. Not yet in `Server.slnx`.                                              |
| `StackDuel.Jobs`             | One AOT console app holding every background job. See [workflows](.github/workflows/README.md). |
| `StackDuel.DbMigrator`       | Schema, reference data, and seeding CLI. See [its README](StackDuel.DbMigrator/README.md).      |
| `StackDuel.TestCommon`       | Shared test helpers, including `SutProvider`. See [its README](StackDuel.TestCommon/README.md). |
| `StackDuel.UnitTests`        | Domain and feature tests. No I/O.                                                               |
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
`./StackDuel.UnitTests/bin/Release/net11.0/StackDuel.UnitTests` runs the suite directly with no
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

Two versions are pinned deliberately and will break if bumped carelessly:

- `xunit.v3.extensibility.core` must exactly match the `xunit.v3.*.mtp-v2` runner version.
- `NSubstitute` is held below 6.0.0 by AutoFixture 4.18.1.

## Formatting

CI runs `dotnet csharpier check .` before the build and fails on any difference. Run
`dotnet csharpier format .` before pushing. Builds use `-warnaserror`, and `.editorconfig`
promotes several style rules to errors, including explicit types over `var` for built-in types.

## Deployment

Build, scan, push, and deploy are described in [.github/workflows/README.md](.github/workflows/README.md).
