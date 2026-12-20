# Workflows

| Workflow | Trigger | What it does |
| --- | --- | --- |
| `build.yml` | `workflow_call` | Format, build, test, publish the native DbMigrator, build/scan/push the server and jobs images. No deployment. |
| `deploy.yml` | `workflow_call` | Run migrations, then roll the Container App and its Container Apps Jobs onto new images. No building. |
| `pull_request.yml` | PR into `master` | `build.yml` with `container: build`. Nothing is pushed or deployed. |
| `release_scrum.yml` | push to `master`, manual | `build.yml` (push) then `deploy.yml` against Scrum. |
| `release_production.yml` | manual | Ancestry guard, `build.yml` (push), then `deploy.yml` against Production. |

Adding an environment means adding one caller workflow. `build.yml` and `deploy.yml` do not change.

## Jobs

`StackDuel.Jobs` is one AOT console app holding every background job. Each Container Apps Job
runs the same image with a different argument:

```
StackDuel.Jobs database-check
```

Register a new job in `JobCatalog.Register`, then add it to `container_app_jobs` in the
infrastructure repo. No assembly scanning, so the compiler sees every registration.

`deploy.yml` discovers jobs by listing Container Apps Jobs named `caj-sdjobs-*` in the
resource group and rolling each onto the new image, so adding a job needs no pipeline change.

Exit codes: 0 success, 1 failed, 2 bad job name, 3 stopped by SIGTERM. Container Apps treats
anything non-zero as a failed execution and retries per `replica_retry_limit`.

## Repository hardening

Already applied to `Stack-Duel/server-minimal`:

- Public, squash-merge only, linear history, branch deleted on merge.
- Rulesets: `master` (PR with 1 approval, code owner review, thread resolution, required
  `build / build` check, no force push, no deletion), `release/**` (no creation, deletion or
  force push), and all tags (no deletion or force push). Org admins can bypass.
- Actions restricted to GitHub-owned plus the eight third-party actions pinned in these
  workflows by SHA, with SHA pinning required and a read-only default workflow token. The
  allowlist is repository level, under Settings, Actions, General.
- Workflow runs from external contributors require approval.
- Secret scanning, push protection, Dependabot alerts, Dependabot security updates, and
  private vulnerability reporting are on.
- `Scrum` deploys only from `master`. `Production` deploys only from `master` or `release/*`
  and requires a reviewer.

Adding a new third-party action means adding its SHA to the Actions allowlist, not just to a
workflow file.

## Remaining setup

### 1Password

Add `OP_SERVICE_ACCOUNT_TOKEN` to the `Scrum` and `Production` environments. Neither has it
yet, so deploys fail until they do.

One vault per environment, `StackDuel-Scrum` and `StackDuel-Production`, each with these
items and fields:

```
op://<vault>/database/connection-string
op://<vault>/azure/client-id
op://<vault>/azure/tenant-id
op://<vault>/azure/subscription-id
```

Give each service account read access to its own vault only.

### Azure

Each environment's app registration needs a federated credential for this repository scoped
to the matching GitHub environment, and the `Contributor` role on the resource group.

```bash
az ad app federated-credential create --id <app-id> --parameters '{
  "name": "github-scrum",
  "issuer": "https://token.actions.githubusercontent.com",
  "subject": "repo:Stack-Duel/server-minimal:environment:Scrum",
  "audiences": ["api://AzureADTokenExchange"]
}'
```

### GHCR

The `server-minimal` package must be public so the Container App can pull without
credentials. Set it under Packages, Package settings, Change visibility after the first push.

### Not available on the free plan

Secret scanning non-provider patterns and validity checks need GitHub Advanced Security.
Everything else above is enabled.

## Going live with production

`release_production.yml` is manual only. Once the production Container App exists, add the
branch trigger:

```yaml
on:
  push:
    branches:
      - release/**
  workflow_dispatch:
```

## Current state

`dotnet build` fails until `StackDuel.DbMigrator` has an entry point. Porting `StackDuel.Data`
from the full server repo turns the pipeline green. The migrate step expects the CLI to accept
a `migrate` subcommand and to read `ConnectionStrings__DefaultConnection`.
