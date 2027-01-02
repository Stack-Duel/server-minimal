$ErrorActionPreference = 'Stop'

$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent $scriptRoot
$projectPath = Join-Path $repoRoot 'StackDuel.Server/StackDuel.Server.csproj'
$skipToken = '__SKIP__'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Error 'dotnet CLI was not found in PATH.'
    exit 1
}

if (-not (Test-Path $projectPath)) {
    Write-Error "Could not find project at $projectPath"
    exit 1
}

function Read-SettingValue {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Prompt,
        [string]$Default = '',
        [switch]$Secret
    )

    $suffix = if ($Default -ne '') { " [$Default]" } else { '' }

    if ($Secret) {
        $secureInput = Read-Host -Prompt ($Prompt + $suffix) -AsSecureString
        $plain = [System.Net.NetworkCredential]::new('', $secureInput).Password

        if ($plain -ieq 'skip') { return $skipToken }
        if ([string]::IsNullOrWhiteSpace($plain)) { return $Default }

        return $plain
    }

    $value = Read-Host -Prompt ($Prompt + $suffix)

    if ($value -ieq 'skip') { return $skipToken }
    if ([string]::IsNullOrWhiteSpace($value)) { return $Default }

    return $value
}

function Set-UserSecret {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Key,
        [Parameter(Mandatory = $true)]
        [AllowEmptyString()]
        [string]$Value
    )

    if ($Value -eq $skipToken -or [string]::IsNullOrEmpty($Value)) {
        Write-Host "Skipping $Key" -ForegroundColor Yellow
        return
    }

    dotnet user-secrets set --project "$projectPath" "$Key" "$Value" | Out-Null
    Write-Host "Set $Key" -ForegroundColor Green
}

Write-Host 'Configure StackDuel.Server user secrets.' -ForegroundColor Cyan
Write-Host "StackDuel.DbMigrator shares the same UserSecretsId, so it picks these up too." -ForegroundColor Cyan
Write-Host "Press Enter to accept a default, or type 'skip' to leave a key unchanged." -ForegroundColor Cyan
Write-Host ''

$settings = @(
    @{ Key = 'Auth0:Domain'; Prompt = 'Auth0 Domain (e.g. your-tenant.us.auth0.com, no https://)'; Default = '' },
    @{ Key = 'Auth0:Audience'; Prompt = "Auth0 Audience (your API's identifier in Auth0)"; Default = '' },
    @{ Key = 'ConnectionStrings:DefaultConnection'; Prompt = 'Postgres connection string'; Default = 'Host=localhost;Port=5432;Database=stackduel;Username=myuser;Password=mypassword' },
    @{ Key = 'Execution:Judge0:BaseUrl'; Prompt = 'Judge0 URL'; Default = 'https://judge0-ce.p.rapidapi.com' },
    @{ Key = 'Execution:Judge0:RapidApiHost'; Prompt = 'Judge0 RapidAPI host (skip if you host Judge0 yourself)'; Default = 'judge0-ce.p.rapidapi.com' },
    @{ Key = 'Execution:Judge0:ApiKey'; Prompt = 'Judge0 API key (hidden while you type)'; Default = ''; Secret = $true },
    @{ Key = 'APPLICATIONINSIGHTS_CONNECTION_STRING'; Prompt = 'Application Insights connection string (optional, hidden while you type)'; Default = ''; Secret = $true }
)

foreach ($setting in $settings) {
    $value = Read-SettingValue -Prompt $setting.Prompt -Default $setting.Default -Secret:([bool]($setting.Secret))
    Set-UserSecret -Key $setting.Key -Value $value
}

Write-Host ''
Write-Host 'Done. Verify with: dotnet user-secrets list --project StackDuel.Server' -ForegroundColor Cyan
