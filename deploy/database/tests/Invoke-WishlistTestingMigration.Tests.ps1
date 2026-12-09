#requires -Version 5.1
[CmdletBinding()]
param([string] $ScriptDomPath)

$ErrorActionPreference = 'Stop'
$directory = Split-Path $PSScriptRoot -Parent
$runner = Join-Path $directory 'Invoke-WishlistTestingMigration.ps1'
$parseErrors = $null
$tokens = $null
$ast = [Management.Automation.Language.Parser]::ParseFile($runner, [ref] $tokens, [ref] $parseErrors)
if ($parseErrors.Count) { throw 'Runner did not parse as PowerShell.' }
# Import only function definitions. The test executor below replaces the production adapter.
foreach ($node in $ast.EndBlock.Statements) {
    if ($node -is [Management.Automation.Language.FunctionDefinitionAst]) {
        Set-Item -Path "Function:script:$($node.Name)" -Value $node.Body.GetScriptBlock()
    }
}

$script:calls = 0
$script:mode = 'Success'
$script:staged = 0
$script:committed = 0
$script:lastBatch = $null
$script:lastBody = $null
$script:passed = 0

function Invoke-WishlistSqlBatch([hashtable] $Policy, [string] $Batch, [string] $Body, [hashtable] $Window) {
    $script:calls++
    $script:lastBatch = $Batch
    $script:lastBody = $Body
    if ($script:mode -eq 'Refuse') { throw 'Fake guard rejected this session before DDL.' }
    if ($script:mode -eq 'Unconfirmed') { return $null }
    $script:staged++
    if ($script:mode -eq 'FailAfterDdl') {
        $script:staged--
        throw 'Fake provider failure after DDL. Password=OFFLINE_TEST_SENTINEL'
    }
    $script:staged--
    $script:committed++
    "APPLIED $($Policy.MigrationId)"
}

function Assert-True([bool] $Condition, [string] $Message) {
    if (-not $Condition) { throw $Message }
}

function Assert-Stops([scriptblock] $Action, [string] $MessagePattern) {
    try {
        $null = & $Action
    } catch {
        Assert-True ($_.Exception.Message -match $MessagePattern) 'Unexpected refusal message.'
        Assert-True ($_.Exception.Message -notmatch 'OFFLINE_TEST_SENTINEL') 'Provider data escaped the diagnostic.'
        return
    }
    throw 'Expected the runner to stop.'
}

function Test-Case([string] $Name, [scriptblock] $Check) {
    $script:calls = 0
    $script:staged = 0
    $script:committed = 0
    $script:mode = 'Success'
    try {
        & $Check
    } catch {
        throw "Offline case failed [$Name]. $($_.Exception.Message)"
    }
    $script:passed++
    "PASS $Name"
}

function Assert-GuardBeforeDdl([string] $Guard, [string] $ExpectedPredicate) {
    $predicate = $Guard.IndexOf($ExpectedPredicate, [StringComparison]::Ordinal)
    $dispatch = $Guard.IndexOf('EXEC sys.sp_executesql @ApprovedUpBody;', [StringComparison]::Ordinal)
    Assert-True ($predicate -ge 0 -and $dispatch -gt $predicate) 'Expected fail-closed SQL guard before DDL.'
}

function New-Evidence {
    $backup = [Guid]::NewGuid().ToString()
    $format = "yyyy-MM-dd'T'HH:mm:ss'Z'"
    $now = [DateTime]::UtcNow
    @{
        targetInstance = $applyArgs.TargetInstance
        targetCatalog = $applyArgs.TargetCatalog
        migrationId = $applyArgs.ApprovedMigrationId
        sqlSha256 = $applyArgs.ApprovedSqlHash
        exclusiveWindow = @{
            confirmedBy = 'Offline operator'
            reference = 'OFFLINE-WINDOW'
            startsAtUtc = $now.AddMinutes(-10).ToString($format)
            endsAtUtc = $now.AddMinutes(10).ToString($format)
            writersQuiesced = $true
        }
        recovery = @{
            verifiedBy = 'Offline reviewer'
            reference = 'OFFLINE-BACKUP'
            backupDatabase = $applyArgs.TargetCatalog
            backupType = 'Full'
            backupCompletedUtc = $now.AddMinutes(-5).ToString($format)
            backupSetGuid = $backup
            restoredBackupSetGuid = $backup
            restoreCatalog = 'OfflineFixtureRehearsal'
            checksumVerified = $true
            verifyOnlyPassed = $true
            restoreRehearsalPassed = $true
        }
    }
}

function Save-Evidence([hashtable] $Evidence) {
    [IO.File]::WriteAllText($evidencePath, (ConvertTo-Json $Evidence -Depth 5))
}

function Assert-InvalidEvidence([scriptblock] $Change, [string] $MessagePattern) {
    $evidence = New-Evidence
    & $Change $evidence
    Save-Evidence $evidence
    try {
        Assert-Stops { Invoke-WishlistTestingMigration @applyArgs } $MessagePattern
        Assert-True ($script:calls -eq 0) 'Rejected evidence reached the executor.'
    } finally {
        Save-Evidence (New-Evidence)
    }
}

$evidencePath = [IO.Path]::GetTempFileName()
$badSqlPath = [IO.Path]::GetTempFileName()
try {
    $applyArgs = @{
        Apply = $true
        TargetInstance = 'LAPTOP-UI1V2NBG'
        TargetCatalog = 'GameDistributionPlatform_Test'
        ApprovedMigrationId = '20261208081356_AddUserWishlists'
        ApprovedSqlHash = '6402E10E802501800F8CCB856EB0D7CDB9F38FFBA917AD428F68259CB695D955'
        OperatorConfirmation = 'APPLY 20261208081356_AddUserWishlists TO LAPTOP-UI1V2NBG/GameDistributionPlatform_Test'
        ScriptDirectory = $directory
        ReadinessEvidencePath = $evidencePath
    }
    $guard = Get-WishlistGuardBatch $directory
    Save-Evidence (New-Evidence)

    Test-Case 'Default CLI is offline dry run' {
        $plan = & $runner
        Assert-True ($plan -match '^DRY RUN .*No connection opened\.$') 'Unexpected default status.'
    }
    Test-Case 'All approval inputs without Apply leave executor untouched' {
        $inputArgs = $applyArgs.Clone()
        $null = $inputArgs.Remove('Apply')
        $plan = Invoke-WishlistTestingMigration @inputArgs
        Assert-True ($plan -match '^DRY RUN' -and $script:calls -eq 0 -and $script:committed -eq 0) 'Default reached executor.'
    }

    foreach ($invalid in @(
        @{ Field = 'TargetInstance'; Value = 'wrong-host'; Reason = 'instance' },
        @{ Field = 'TargetCatalog'; Value = 'GameDistributionPlatform_Test_Ext'; Reason = 'catalog' },
        @{ Field = 'TargetCatalog'; Value = 'gamedistributionplatform_test'; Reason = 'catalog' },
        @{ Field = 'TargetCatalog'; Value = 'GameDistributionPlatformDb'; Reason = 'catalog' },
        @{ Field = 'TargetCatalog'; Value = 'GameDistributionPlatform_Demo'; Reason = 'catalog' },
        @{ Field = 'TargetCatalog'; Value = 'GameDistributionPlatform_Demo_RestoreCheck'; Reason = 'catalog' },
        @{ Field = 'TargetCatalog'; Value = 'master'; Reason = 'catalog' },
        @{ Field = 'TargetCatalog'; Value = 'model'; Reason = 'catalog' },
        @{ Field = 'TargetCatalog'; Value = 'msdb'; Reason = 'catalog' },
        @{ Field = 'TargetCatalog'; Value = 'tempdb'; Reason = 'catalog' },
        @{ Field = 'ApprovedMigrationId'; Value = '20261108032935_InitialCreate'; Reason = 'migration ID' },
        @{ Field = 'ApprovedSqlHash'; Value = ('0' * 64); Reason = 'SHA-256' },
        @{ Field = 'OperatorConfirmation'; Value = ''; Reason = 'operator confirmation' },
        @{ Field = 'ReadinessEvidencePath'; Value = ''; Reason = 'Readiness evidence' }
    )) {
        Test-Case "Reject invalid or missing $($invalid.Field) [$($invalid.Value)]" {
            $inputArgs = $applyArgs.Clone()
            $inputArgs[$invalid.Field] = $invalid.Value
            Assert-Stops { Invoke-WishlistTestingMigration @inputArgs } $invalid.Reason
            Assert-True ($script:calls -eq 0) 'Invalid inputs reached executor.'
        }
    }

    Test-Case 'Unsupported action and credentials parameters are rejected at CLI binding' {
        Assert-Stops { & $runner -Action Rollback } 'parameter'
        Assert-Stops { & $runner -ConnectionString 'Password=OFFLINE_TEST_SENTINEL' } 'parameter'
    }
    Test-Case 'Tampered SQL bytes are rejected before opening a session' {
        [IO.File]::WriteAllText($badSqlPath, 'SELECT 1;')
        Assert-Stops { Invoke-WishlistTestingMigration @applyArgs -SqlPath $badSqlPath } 'does not match'
        Assert-True ($script:calls -eq 0) 'Tampered script reached executor.'
    }
    Test-Case 'Schema helper refuses an unsupported GO envelope even with matching local bytes' {
        [IO.File]::WriteAllText($badSqlPath, "BEGIN TRANSACTION;`nSELECT 1;`nCOMMIT;`nGO 2`n")
        $hash = Get-WishlistSha256 ([IO.File]::ReadAllBytes($badSqlPath))
        Assert-Stops { Get-ApprovedWishlistBody $badSqlPath $hash } 'Unsupported Wishlist SQL batch envelope'
    }
    Test-Case 'Absent recovery evidence is refused' {
        Assert-InvalidEvidence { param($e) $null = $e.Remove('recovery') } 'Recovery evidence'
    }
    Test-Case 'Absent exclusive window attestation is refused' {
        Assert-InvalidEvidence { param($e) $null = $e.Remove('exclusiveWindow') } 'Exclusive Testing window evidence'
    }
    Test-Case 'Expired exclusive window is refused' {
        Assert-InvalidEvidence { param($e) $e.exclusiveWindow.endsAtUtc = '2000-01-01T00:00:00Z' } 'window is not active'
    }
    Test-Case 'Unverified backup or restore of a different backup set is refused' {
        Assert-InvalidEvidence { param($e) $e.recovery.verifyOnlyPassed = $false } 'Recovery evidence'
        Assert-InvalidEvidence { param($e) $e.recovery.restoredBackupSetGuid = [Guid]::NewGuid().ToString() } 'Recovery evidence'
    }
    Test-Case 'A backup or rehearsal targeting a protected catalog is refused' {
        Assert-InvalidEvidence { param($e) $e.recovery.backupDatabase = 'GameDistributionPlatform_Demo' } 'Recovery evidence'
        Assert-InvalidEvidence { param($e) $e.recovery.restoreCatalog = 'GameDistributionPlatform_Demo_RestoreCheck' } 'Recovery evidence'
    }

    foreach ($predicate in @(
        'SERVERPROPERTY(''ServerName'')',
        "DB_NAME(), N'') COLLATE Latin1_General_100_BIN2 <> N'GameDistributionPlatform_Test'",
        "WHERE name = N'UserWishlists'",
        'COUNT_BIG(*) FROM dbo.__EFMigrationsHistory WITH (TABLOCKX, HOLDLOCK)) <> 2',
        '20261108032935_InitialCreate',
        '20261114091110_AddUniqueIndexToNormalizedEmail',
        "OBJECT_ID(N'dbo.AspNetUsers', N'U')",
        "OBJECT_ID(N'dbo.Games', N'U')",
        "i.is_primary_key = 1",
        'B3230D3EF759A0281B15435ABEEAAD07C5DA6EDBBA0AC53AD1904C0999A28021',
        'COUNT_BIG(*) FROM dbo.UserLibraries WITH (TABLOCK, HOLDLOCK)',
        '@LockResult NOT IN (0, 1)',
        'SYSUTCDATETIME() >= @WindowEndUtc'
    )) {
        Test-Case "Guard before DDL [$predicate]" {
            Assert-GuardBeforeDdl $guard $predicate
        }
    }
    Test-Case 'Server guard refusal does not commit' {
        $script:mode = 'Refuse'
        Assert-Stops { Invoke-WishlistTestingMigration @applyArgs } 'migration stopped'
        Assert-True ($script:calls -eq 1 -and $script:committed -eq 0) 'A rejected session committed.'
    }
    Test-Case 'Post-DDL failure follows rollback design and provider diagnostic is redacted' {
        $script:mode = 'FailAfterDdl'
        Assert-GuardBeforeDdl $guard 'SET XACT_ABORT ON;'
        Assert-GuardBeforeDdl $guard 'BEGIN TRANSACTION;'
        Assert-True ($guard -match '(?s)EXEC sys\.sp_executesql @ApprovedUpBody;.*XACT_STATE\(\) <> 1 OR @@TRANCOUNT <> 1.*COMMIT TRANSACTION;.*XACT_STATE\(\) <> 0 OR @@TRANCOUNT <> 0.*END TRY\s+BEGIN CATCH\s+IF XACT_STATE\(\) <> 0 ROLLBACK TRANSACTION;\s+THROW;') 'Missing fail-closed transaction shape.'
        Assert-Stops { Invoke-WishlistTestingMigration @applyArgs } 'migration stopped'
        Assert-True ($script:calls -eq 1 -and $script:committed -eq 0 -and $script:staged -eq 0) 'Fake transaction was not discarded.'
    }
    Test-Case 'A missing commit receipt has no automatic retry' {
        $script:mode = 'Unconfirmed'
        Assert-Stops { Invoke-WishlistTestingMigration @applyArgs } 'Successful commit was not confirmed'
        Assert-True ($script:calls -eq 1) 'Unexpected retry.'
    }
    Test-Case 'Exactly one reviewed migration body is submitted after approval' {
        $result = Invoke-WishlistTestingMigration @applyArgs
        Assert-True ($result -ceq 'APPLIED 20261208081356_AddUserWishlists on GameDistributionPlatform_Test.') 'Missing fake receipt.'
        Assert-True ($script:calls -eq 1 -and $script:committed -eq 1) 'Expected one guarded submission.'
        Assert-True ($script:lastBatch -ceq $guard -and $script:lastBody -match '20261208081356_AddUserWishlists' -and
            $script:lastBody -notmatch 'InitialCreate|AddUniqueIndexToNormalizedEmail|(?m)^GO\b|(?m)^COMMIT\b') 'Unexpected payload.'
        Assert-True ([regex]::Matches($script:lastBatch, 'EXEC sys\.sp_executesql @ApprovedUpBody;').Count -eq 1) 'Expected exactly one migration dispatch.'
    }
    if ($ScriptDomPath) {
        Test-Case 'ScriptDom parses the complete guarded batch and reviewed migration statements offline' {
            Add-Type -Path (Resolve-Path -LiteralPath $ScriptDomPath).ProviderPath
            $parser = [Microsoft.SqlServer.TransactSql.ScriptDom.TSql160Parser]::new($true)
            foreach ($sql in @($script:lastBatch, $script:lastBody)) {
                $errors = $null
                $reader = [IO.StringReader]::new($sql)
                try { $parsed = $parser.Parse($reader, [ref] $errors) } finally { $reader.Dispose() }
                Assert-True ($errors.Count -eq 0) (($errors | ForEach-Object { "$($_.Line):$($_.Column) $($_.Message)" }) -join ' | ')
                Assert-True ($parsed.Batches.Count -eq 1) 'Each submitted SQL command must have exactly one batch.'
            }
            $statements = ($parsed.Batches[0].Statements | ForEach-Object { $_.GetType().Name }) -join ','
            Assert-True ($statements -ceq 'CreateTableStatement,CreateIndexStatement,CreateIndexStatement,InsertStatement') 'Unexpected migration statement types.'
        }
    }
    "PASS $script:passed offline Wishlist runner cases. No real SQL executor used."
} finally {
    Remove-Item -LiteralPath $evidencePath, $badSqlPath
}
