#requires -Version 5.1
param(
    [Parameter(Mandatory)] [ValidateSet('Create', 'Migrate', 'Verify', 'Backup')] [string] $Action,
    [switch] $Apply,
    [string] $ConfirmTarget,
    [string] $BackupDirectory,
    [switch] $TrustLocalCertificate
)

$ErrorActionPreference = 'Stop'
$server = 'lpc:LAPTOP-UI1V2NBG'
$demo = 'GameDistributionPlatform_Demo'
$target = if ($Action -eq 'Create') { 'master' } else { $demo }
$script = @{
    Create = 'create-demo-database.sql'
    Migrate = 'migrations-demo.sql'
    Verify = 'verify-demo-schema.sql'
    Backup = 'backup-demo.sql'
}[$Action]

if ($Action -ne 'Verify') {
    if (-not $Apply) {
        Write-Host "DRY RUN $Action. SQL Server $server, connection catalog $target, write target $demo. No connection opened."
        return
    }
    if ($ConfirmTarget -cne $demo) { throw "Specify -ConfirmTarget $demo after approving this write." }
}

$variables = @("ApprovedDemoTarget=$demo")
if ($Action -eq 'Backup') {
    # SQLCMD thay biến trước khi parse T-SQL, nên chỉ chuyển đường dẫn đã kiểm tra.
    if ($BackupDirectory -notmatch '^[A-Za-z]:\\' -or $BackupDirectory -match '[<>"/|?*''$\x00-\x1F]|(^|\\)\.\.?($|\\)') {
        throw 'Use an approved absolute local backup directory without quotes, SQLCMD variables or dot segments.'
    }
    $directory = Get-Item -LiteralPath $BackupDirectory
    $fullPath = $directory.FullName.TrimEnd('\')
    $repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path.TrimEnd('\')
    if (-not $directory.PSIsContainer -or $fullPath -notmatch '^[A-Za-z]:\\[^:]+$' -or $fullPath.Length -gt 170 -or
        $fullPath.Equals($repo, [StringComparison]::OrdinalIgnoreCase) -or
        $fullPath.StartsWith($repo + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Use a dedicated existing directory outside the repository, not a drive root.'
    }
    $drive = [IO.DriveInfo]::new([IO.Path]::GetPathRoot($fullPath))
    if ($drive.DriveType -ne [IO.DriveType]::Fixed) { throw 'Backup directory must be on a local fixed drive.' }
    for ($folder = $directory; $null -ne $folder; $folder = $folder.Parent) {
        if ($folder.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Backup directory must not use reparse points.' }
    }
    $variables += ('DemoBackupDirectory="{0}"' -f $fullPath)
}

$tool = (Get-Command sqlcmd.exe -CommandType Application | Select-Object -First 1).Source
$options = @('-S', $server, '-d', $target, '-E', '-N', '-I', '-b', '-X1', '-l', '5', '-t', '300', '-i', $script)
if ($TrustLocalCertificate) { $options += '-C' }
if ($Action -ne 'Verify') { $options += @('-v') + $variables }

Push-Location $PSScriptRoot
try {
    & $tool @options
    if ($LASTEXITCODE -ne 0) { throw "sqlcmd failed during $Action. Stop and review the database state." }
} finally {
    Pop-Location
}
