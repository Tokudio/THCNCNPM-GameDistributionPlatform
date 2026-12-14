[CmdletBinding()]
param(
    [switch] $WalletOff,
    [switch] $NoBuild
)

$ErrorActionPreference = 'Stop'
$webApiProject = Join-Path $PSScriptRoot '../../backend/src/GameDistributionPlatform.WebApi/GameDistributionPlatform.WebApi.csproj'

$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
try {
    $keyBytes = New-Object byte[] 32
    $rng.GetBytes($keyBytes)
    $signingKey = [Convert]::ToBase64String($keyBytes)
}
finally {
    $rng.Dispose()
}

$settings = @{
    DOTNET_ENVIRONMENT = 'Development'
    ASPNETCORE_ENVIRONMENT = 'Development'
    ASPNETCORE_FORWARDEDHEADERS_ENABLED = 'false'
    ConnectionStrings__DefaultConnection = 'Server=lpc:LAPTOP-UI1V2NBG;Database=GameDistributionPlatformDb;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5;Connect Retry Count=0;MultipleActiveResultSets=False;Application Name=GDP.LocalMainWallet'
    Jwt__Issuer = 'GameDistributionPlatform.LocalMainWallet'
    Jwt__Audience = 'GameDistributionPlatform.LocalMainWallet.Web'
    Jwt__SigningKey = $signingKey
    Wallet__LocalMainDevelopment = 'true'
    Wallet__Enabled = (-not $WalletOff.IsPresent).ToString().ToLowerInvariant()
    Wallet__AllowedServer = 'LAPTOP-UI1V2NBG'
    Wallet__AllowedCatalog = 'GameDistributionPlatformDb'
    Wallet__SchemaMigrationId = '20261211004923_EnforceSingleSucceededPaymentPerOrder'
    Wallet__LimitsApproved = 'true'
    Wallet__MinimumTopup = '10000'
    Wallet__MaximumTopup = '5000000'
    Wallet__MaximumCredit24Hours = '10000000'
    Wallet__MaximumBalance = '20000000'
}

$previous = @{}
$runArgs = @('run', '--project', $webApiProject, '--configuration', 'Release', '--no-launch-profile')
if ($NoBuild) { $runArgs += '--no-build' }
try {
    foreach ($item in $settings.GetEnumerator()) {
        $previous[$item.Key] = [Environment]::GetEnvironmentVariable($item.Key, 'Process')
        [Environment]::SetEnvironmentVariable($item.Key, $item.Value, 'Process')
    }
    & dotnet @runArgs
    if ($LASTEXITCODE -ne 0) { throw "Local Main Wallet WebApi exited with code $LASTEXITCODE." }
}
finally {
    foreach ($item in $previous.GetEnumerator()) {
        [Environment]::SetEnvironmentVariable($item.Key, $item.Value, 'Process')
    }
}
