[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateSet('migrate', 'seed', 'status', 'baseline', 'reset', 'grant-admin', 'new-script', 'fresh', 'pending', 'help')]
    [string]$Command = 'help',

    [Parameter(Position = 1, ValueFromRemainingArguments = $true)]
    [string[]]$Rest = @()
)

$ErrorActionPreference = 'Stop'

$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent $scriptRoot
$projectPath = Join-Path $repoRoot 'StackDuel.DbMigrator/StackDuel.DbMigrator.csproj'

if (-not (Test-Path $projectPath)) {
    Write-Error "Could not find project at $projectPath"
    exit 1
}

function Invoke-Migrator {
    param([string[]]$MigratorArgs)

    Write-Host "dbmigrator $($MigratorArgs -join ' ')" -ForegroundColor DarkGray
    dotnet run --project "$projectPath" -- @MigratorArgs
    exit $LASTEXITCODE
}

function Show-Help {
    Write-Host 'StackDuel database commands' -ForegroundColor Cyan
    Write-Host ''
    Write-Host '  migrate [--dry-run] [--create-database]   Apply schema and reference scripts'
    Write-Host '  seed [--dev] [--e2e] [--dry-run]          Apply throwaway data'
    Write-Host '  status                                    Show applied and pending scripts'
    Write-Host '  baseline [--yes]                          Journal pending scripts without running them'
    Write-Host '  reset --force [--dev] [--e2e]             Drop every table, then migrate from scratch'
    Write-Host '  grant-admin <username>                    Add an existing user to the admin group'
    Write-Host '  new-script <group> <name>                 Create a dated empty script (schema|reference|dev|e2e)'
    Write-Host ''
    Write-Host '  fresh                                     reset --force --dev, for a clean local database'
    Write-Host '  pending                                   migrate --dry-run, lists what would run'
    Write-Host ''
    Write-Host '  Every command accepts -c <connection> and -v. Without -c the connection resolves from'
    Write-Host '  ConnectionStrings__DefaultConnection, then user secrets, then appsettings.json.'
    Write-Host ''
    Write-Host 'Examples:' -ForegroundColor Cyan
    Write-Host '  ./scripts/db.ps1 new-script schema CreateUsersTable'
    Write-Host '  ./scripts/db.ps1 migrate'
    Write-Host '  ./scripts/db.ps1 status -v'
}

switch ($Command) {
    'help' { Show-Help }
    'fresh' { Invoke-Migrator (@('reset', '--force', '--dev') + $Rest) }
    'pending' { Invoke-Migrator (@('migrate', '--dry-run') + $Rest) }
    default { Invoke-Migrator (@($Command) + $Rest) }
}
