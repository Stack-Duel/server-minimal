[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ContainerApp,

    [Parameter(Mandatory = $true)]
    [string]$ResourceGroup,

    [Parameter(Mandatory = $true)]
    [string]$ConnectionString,

    [Parameter(Mandatory = $true)]
    [string]$Auth0Domain,

    [Parameter(Mandatory = $true)]
    [string]$Auth0Audience,

    [switch]$RemoveLegacySettings
)

$ErrorActionPreference = 'Stop'

$secretName = 'setting-connectionstrings-defaultconnection'

if (-not (Get-Command az -ErrorAction SilentlyContinue)) {
    Write-Error 'Azure CLI was not found in PATH.'
    exit 1
}

$account = az account show --query name -o tsv 2>$null
if (-not $account) {
    Write-Error 'Not signed in to Azure. Run: az login'
    exit 1
}

Write-Host "Subscription: $account" -ForegroundColor Cyan
Write-Host "Container app: $ContainerApp ($ResourceGroup)" -ForegroundColor Cyan
Write-Host ''

Write-Host 'Storing the connection string as a secret' -ForegroundColor Cyan
az containerapp secret set `
    --name $ContainerApp `
    --resource-group $ResourceGroup `
    --secrets "$secretName=$ConnectionString" `
    --output none
if ($LASTEXITCODE -ne 0) { Write-Error 'Failed to set the secret.'; exit 1 }

Write-Host 'Applying environment variables' -ForegroundColor Cyan
az containerapp update `
    --name $ContainerApp `
    --resource-group $ResourceGroup `
    --set-env-vars `
        "ConnectionStrings__DefaultConnection=secretref:$secretName" `
        "Auth0__Domain=$Auth0Domain" `
        "Auth0__Audience=$Auth0Audience" `
    --output none
if ($LASTEXITCODE -ne 0) { Write-Error 'Failed to update environment variables.'; exit 1 }

if ($RemoveLegacySettings) {
    Write-Host 'Removing settings this app does not read' -ForegroundColor Yellow
    az containerapp update `
        --name $ContainerApp `
        --resource-group $ResourceGroup `
        --remove-env-vars KeyVault__Uri MessageBus__Transport AzureStorage__ConnectionString MessageBus__AzureServiceBus__ConnectionString `
        --output none
}

Write-Host ''
Write-Host 'Configured environment variables:' -ForegroundColor Cyan
az containerapp show --name $ContainerApp --resource-group $ResourceGroup `
    --query "properties.template.containers[0].env[].name" -o tsv

Write-Host ''
Write-Host 'Done. Required keys are ConnectionStrings__DefaultConnection, Auth0__Domain, Auth0__Audience.' -ForegroundColor Cyan
