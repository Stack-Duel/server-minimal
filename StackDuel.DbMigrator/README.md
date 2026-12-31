# StackDuel.DbMigrator

Native AOT console app that owns the database schema, the reference data the application cannot
start without, and the throwaway data a developer or a Playwright run needs.

The commands come from [postgres-migrator](https://github.com/admclamb/postgres-migrator). This project
holds the SQL scripts and `grant-admin`.

`deploy.yml` publishes it as a standalone binary and runs `migrate` before rolling the Container
App onto a new image.

## Connection string

Every command resolves the connection in this order, and fails with a message naming all three if
none is set:

1. `--connection` / `-c`
2. `ConnectionStrings__DefaultConnection` in the environment
3. user secrets for this project

```bash
dotnet user-secrets --project StackDuel.DbMigrator set "ConnectionStrings:DefaultConnection" "Host=localhost;Database=stackduel;Username=postgres;Password=postgres"
```

A connection string with no password gets one from Entra, which is how the
deploy authenticates to Azure Postgres. Supplying a password locally skips that path entirely.

## Commands

Run from the repository root with `dotnet run --project StackDuel.DbMigrator -- <command>`, or
invoke the published binary directly.

| Command | What it does |
| --- | --- |
| `migrate` | Apply the `schema` and `reference` groups. What a deploy runs. |
| `status` | Table of applied, pending, and repeatable scripts per group. Read-only. |
| `seed --dev` / `--e2e` | Apply throwaway data. Never run by the API or a deploy. |
| `reset --force` | Drop every table and migrate from scratch. Development only. |
| `baseline` | Journal pending scripts as applied without running them. Once, on a pre-DbUp database. |
| `grant-admin <username>` | Add an existing user to the `admin` group. |
| `new-script <group> <name>` | Create an empty `.sql` file with the next dated filename. |

Shared options: `--connection`, `--verbose` (echo every statement), and on the group-aware
commands `--groups` (limit the run). `migrate` and `seed` both take `--dry-run` to list pending
scripts without touching the database.

Exit codes are 0 for success and 1 for failure.

### Everyday loop

```bash
dotnet run --project StackDuel.DbMigrator -- status
dotnet run --project StackDuel.DbMigrator -- migrate --create-database
dotnet run --project StackDuel.DbMigrator -- seed --dev
```

`--create-database` creates the database first if it does not exist, which is usually what you
want on a fresh machine and never what you want against a deployed environment.

### Starting over locally

```bash
dotnet run --project StackDuel.DbMigrator -- reset --force --dev
```

`--force` is required and confirms that losing every row is intended.

## Script groups

Each group journals into its own table (`dbup_<group>_journal`), so groups advance independently.

| Group | Directory | Applied by |
| --- | --- | --- |
| `schema` | `Scripts/Schema` | `migrate` |
| `reference` | `Scripts/Reference` | `migrate` |
| `dev` | `Scripts/Dev` | `seed --dev` |
| `e2e` | `Scripts/E2E` | `seed --e2e` |

`schema` holds tables, indexes, and constraints. `reference` holds lookup data the application
cannot start without: permissions, roles, feature flags, languages, game modes.

## Adding a migration

```bash
dotnet run --project StackDuel.DbMigrator -- new-script schema add-match-table
```

That writes `Scripts/Schema/<yyyyMMdd><nnnn>_add-match-table.sql`, picking the next sequence
number for today. Scripts are embedded resources matched by `Scripts\**\*.sql` in the csproj, so a
new file is picked up with no project edit, but it must be rebuilt before it will run.

Scripts run in ordinal filename order, which is why the date and sequence prefix matters. Names
may contain only letters, digits, hyphens, and underscores.

A script under a `Repeatable` subdirectory runs on every invocation rather than once. Use it for
views, functions, and anything else safe to reapply. Everything else runs once and is journaled.

## Concurrency

`MigrationLock` takes a Postgres advisory lock for the duration of a run, so two deploys racing
each other serialize instead of interleaving scripts.

## Groups, roles and permissions

A user belongs to groups, a group has roles, and a role has permissions. `Authorization.sql` in the
`reference` group seeds the `default-user` and `admin` groups, a role for each, and the
`submission:create` permission for `default-user`. The `admin` role has no permissions yet.
It runs on every `migrate` and only adds or updates. Removing a permission needs its own migration.

`grant-admin` adds a user to the `admin` group and records it in `audit_log_entries`. Running it again
for the same user changes nothing. Audit entries keep the username and have no foreign key to `users`,
so they outlive the account.
