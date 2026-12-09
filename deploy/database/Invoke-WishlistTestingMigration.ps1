#requires -Version 5.1
[CmdletBinding(PositionalBinding = $false)]
param(
    [switch] $Apply,
    [string] $TargetInstance,
    [string] $TargetCatalog,
    [string] $ApprovedMigrationId,
    [string] $ApprovedSqlHash,
    [string] $OperatorConfirmation,
    [string] $ReadinessEvidencePath,
    [string] $SqlPath
)

$ErrorActionPreference = 'Stop'

function Get-WishlistSha256 {
    param([byte[]] $Bytes)

    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        [BitConverter]::ToString($sha.ComputeHash($Bytes)).Replace('-', '')
    } finally {
        $sha.Dispose()
    }
}

function Get-ApprovedWishlistBody {
    param([string] $Path, [string] $ExpectedHash)

    try {
        $bytes = [IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Path -ErrorAction Stop).ProviderPath)
    } catch {
        throw 'The reviewed Wishlist Up SQL could not be read.'
    }
    if ((Get-WishlistSha256 $bytes) -cne $ExpectedHash) {
        throw 'Wishlist Up SQL SHA-256 does not match the reviewed bytes.'
    }

    # Only the exact reviewed EF single-batch envelope is accepted. The runner owns the transaction.
    $text = [Text.UTF8Encoding]::new($false, $true).GetString($bytes).TrimStart([char]0xFEFF)
    $envelope = [regex]::Match($text, '(?s)\ABEGIN TRANSACTION;\r?\n(?<body>.*?)\r?\nCOMMIT;\r?\nGO(?:\r?\n)+\z')
    $body = $envelope.Groups['body'].Value
    if (-not $envelope.Success -or $body -match '(?im)^\s*(GO\b|:|BEGIN TRANSACTION\b|COMMIT\b|ROLLBACK\b)') {
        throw 'Unsupported Wishlist SQL batch envelope.'
    }
    $body
}

function Get-WishlistGuardBatch {
    param([string] $ScriptDirectory)

    $source = [IO.File]::ReadAllText((Join-Path $ScriptDirectory 'verify-demo-schema.sql')) -replace '\r\n?', "`n"
    $fragment = [regex]::Match($source, '(?ms)^-- BEGIN SCHEMA FINGERPRINT\n(?<sql>.*?)^-- END SCHEMA FINGERPRINT$')
    $fingerprintSql = $fragment.Groups['sql'].Value
    $fragmentHash = '67196ACB47C7C8F422DB0CF06E7B312C1F3C9EFA1C60FCF73C0373690915CC49'
    if (-not $fragment.Success -or (Get-WishlistSha256 ([Text.Encoding]::UTF8.GetBytes($fingerprintSql))) -cne $fragmentHash) {
        throw 'The approved schema fingerprint query changed. Review before executing.'
    }
    $guard = [IO.File]::ReadAllText((Join-Path $ScriptDirectory 'wishlist-testing-migration-guard.sql'))
    $marker = '-- INCLUDE APPROVED SCHEMA FINGERPRINT'
    if ([regex]::Matches($guard, [regex]::Escape($marker)).Count -ne 1) {
        throw 'The Wishlist guard must contain exactly one fingerprint marker.'
    }
    $guard.Replace($marker, $fingerprintSql)
}

function ConvertFrom-WishlistUtc {
    param([string] $Value)

    $utc = [DateTimeOffset]::MinValue
    $style = [Globalization.DateTimeStyles]::AssumeUniversal
    if (-not [DateTimeOffset]::TryParseExact($Value, "yyyy-MM-dd'T'HH:mm:ss'Z'",
        [Globalization.CultureInfo]::InvariantCulture, $style, [ref] $utc)) {
        throw 'Readiness evidence requires UTC timestamps in yyyy-MM-ddTHH:mm:ssZ format.'
    }
    $utc.UtcDateTime
}

function Get-WishlistReadiness {
    param([string] $Path, [hashtable] $Policy)

    if ([string]::IsNullOrWhiteSpace($Path)) { throw 'Readiness evidence is required before Apply.' }
    try {
        $evidence = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $Path -ErrorAction Stop).ProviderPath) |
            ConvertFrom-Json -ErrorAction Stop
    } catch {
        throw 'Readiness evidence must be a readable JSON object.'
    }
    if ($evidence -isnot [pscustomobject] -or $Policy.Instance -cne $evidence.targetInstance -or
        $Policy.Catalog -cne $evidence.targetCatalog -or $Policy.MigrationId -cne $evidence.migrationId -or
        $Policy.SqlHash -cne $evidence.sqlSha256) {
        throw 'Readiness evidence does not match the approved target, migration and SQL hash.'
    }
    $window = $evidence.exclusiveWindow
    if ($window.writersQuiesced -isnot [bool] -or -not $window.writersQuiesced -or
        [string]::IsNullOrWhiteSpace($window.confirmedBy) -or [string]::IsNullOrWhiteSpace($window.reference)) {
        throw 'Exclusive Testing window evidence is required.'
    }
    $start = ConvertFrom-WishlistUtc $window.startsAtUtc
    $end = ConvertFrom-WishlistUtc $window.endsAtUtc
    $now = [DateTime]::UtcNow
    if ($now -lt $start -or $now -ge $end) { throw 'The approved exclusive Testing window is not active.' }

    $recovery = $evidence.recovery
    $backupSet = [Guid]::Empty
    $restoredSet = [Guid]::Empty
    $protected = @($Policy.Catalog, 'GameDistributionPlatformDb', 'GameDistributionPlatform_Demo',
        'GameDistributionPlatform_Demo_RestoreCheck', 'master', 'model', 'msdb', 'tempdb')
    if ($Policy.Catalog -cne $recovery.backupDatabase -or 'Full' -cne $recovery.backupType -or
        $recovery.checksumVerified -isnot [bool] -or -not $recovery.checksumVerified -or
        $recovery.verifyOnlyPassed -isnot [bool] -or -not $recovery.verifyOnlyPassed -or
        $recovery.restoreRehearsalPassed -isnot [bool] -or -not $recovery.restoreRehearsalPassed -or
        [string]::IsNullOrWhiteSpace($recovery.reference) -or [string]::IsNullOrWhiteSpace($recovery.verifiedBy) -or
        $recovery.restoreCatalog -isnot [string] -or [string]::IsNullOrWhiteSpace($recovery.restoreCatalog) -or
        $recovery.restoreCatalog.Trim() -iin $protected -or
        -not [Guid]::TryParse($recovery.backupSetGuid, [ref] $backupSet) -or $backupSet -eq [Guid]::Empty -or
        -not [Guid]::TryParse($recovery.restoredBackupSetGuid, [ref] $restoredSet) -or $restoredSet -ne $backupSet) {
        throw 'Recovery evidence must verify the same full Testing backup and isolated restore rehearsal.'
    }
    $backupTime = ConvertFrom-WishlistUtc $recovery.backupCompletedUtc
    if ($backupTime -lt $start -or $backupTime -gt $now) {
        throw 'The verified backup must have completed in the active exclusive Testing window.'
    }
    @{ WindowStartUtc = $start; WindowEndUtc = $end }
}

function Invoke-WishlistSqlBatch {
    param([hashtable] $Policy, [string] $Batch, [string] $Body, [hashtable] $Window)

    $connection = $null
    try {
        $settings = [System.Data.SqlClient.SqlConnectionStringBuilder]::new()
        $settings.DataSource = 'lpc:' + $Policy.Instance
        $settings.InitialCatalog = $Policy.Catalog
        $settings.IntegratedSecurity = $true
        $settings.Encrypt = $true
        $settings.TrustServerCertificate = $true
        $settings.ConnectTimeout = 5
        $settings.Pooling = $false
        $settings.ConnectRetryCount = 0
        $settings.ApplicationName = 'GameDistributionPlatform.WishlistTestingMigration'
        $connection = [System.Data.SqlClient.SqlConnection]::new($settings.ConnectionString)
        $connection.Open()
        $command = $connection.CreateCommand()
        try {
            $command.CommandTimeout = 120
            $command.CommandText = $Batch
            $command.Parameters.Add('@ApprovedUpBody', [Data.SqlDbType]::NVarChar, -1).Value = $Body
            $command.Parameters.Add('@WindowStartUtc', [Data.SqlDbType]::DateTime2).Value = $Window.WindowStartUtc
            $command.Parameters.Add('@WindowEndUtc', [Data.SqlDbType]::DateTime2).Value = $Window.WindowEndUtc
            $command.ExecuteScalar()
        } finally {
            $command.Dispose()
        }
    } finally {
        if ($null -ne $connection) { $connection.Dispose() }
    }
}

function Invoke-WishlistTestingMigration {
    [CmdletBinding(PositionalBinding = $false)]
    param(
        [switch] $Apply,
        [string] $TargetInstance,
        [string] $TargetCatalog,
        [string] $ApprovedMigrationId,
        [string] $ApprovedSqlHash,
        [string] $OperatorConfirmation,
        [string] $ReadinessEvidencePath,
        [string] $SqlPath,
        [Parameter(Mandatory)] [string] $ScriptDirectory
    )

    $policy = @{
        Instance = 'LAPTOP-UI1V2NBG'
        Catalog = 'GameDistributionPlatform_Test'
        MigrationId = '20261208081356_AddUserWishlists'
        SqlHash = '6402E10E802501800F8CCB856EB0D7CDB9F38FFBA917AD428F68259CB695D955'
    }
    if (($Apply -or $PSBoundParameters.ContainsKey('TargetInstance')) -and $TargetInstance -cne $policy.Instance) {
        throw 'Specify the exact approved SQL Server instance.'
    }
    if (($Apply -or $PSBoundParameters.ContainsKey('TargetCatalog')) -and $TargetCatalog -cne $policy.Catalog) {
        throw 'Specify the exact approved Testing catalog.'
    }
    if (($Apply -or $PSBoundParameters.ContainsKey('ApprovedMigrationId')) -and $ApprovedMigrationId -cne $policy.MigrationId) {
        throw 'Specify the exact approved Wishlist migration ID.'
    }
    if (($Apply -or $PSBoundParameters.ContainsKey('ApprovedSqlHash')) -and $ApprovedSqlHash -ine $policy.SqlHash) {
        throw 'Specify the approved Wishlist SQL SHA-256.'
    }
    if (-not $Apply) {
        return "DRY RUN $($policy.Instance)/$($policy.Catalog) $($policy.MigrationId) SHA256=$($policy.SqlHash). No connection opened."
    }
    $confirmation = "APPLY $($policy.MigrationId) TO $($policy.Instance)/$($policy.Catalog)"
    if ($OperatorConfirmation -cne $confirmation) { throw 'Explicit operator confirmation is required before Apply.' }
    $window = Get-WishlistReadiness $ReadinessEvidencePath $policy
    if (-not $SqlPath) { $SqlPath = Join-Path $ScriptDirectory '../../artifacts/phase1221/wishlist-up.sql' }
    $body = Get-ApprovedWishlistBody $SqlPath $policy.SqlHash
    $batch = Get-WishlistGuardBatch $ScriptDirectory

    try {
        $result = Invoke-WishlistSqlBatch $policy $batch $body $window
    } catch {
        # Never render the provider message, command parameters or connection string.
        $failure = $_.Exception
        while ($null -ne $failure -and $failure -isnot [System.Data.SqlClient.SqlException]) {
            $failure = $failure.InnerException
        }
        if ($null -ne $failure) {
            throw "Wishlist migration stopped (SQL error $($failure.Number)). Verify target schema and history before any retry."
        }
        throw 'Wishlist migration stopped. Verify target schema and history before any retry.'
    }
    if ($result -cne "APPLIED $($policy.MigrationId)") {
        throw 'Successful commit was not confirmed. Verify target schema and history before any retry.'
    }
    "APPLIED $($policy.MigrationId) on $($policy.Catalog)."
}

Invoke-WishlistTestingMigration @PSBoundParameters -ScriptDirectory $PSScriptRoot
