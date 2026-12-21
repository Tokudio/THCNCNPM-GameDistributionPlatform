$ErrorActionPreference = 'Stop'
$frontendPath = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../frontend')).Path
$angularCli = Join-Path $frontendPath 'node_modules/@angular/cli/bin/ng.js'

$listeners = netstat.exe -ano | Select-String '^\s*TCP\s+\S+:4200\s+\S+\s+LISTENING\s+\d+\s*$'
if ($listeners) {
    $listenerIds = @($listeners | ForEach-Object {
        [int](($_.Line.Trim() -split '\s+')[-1])
    } | Sort-Object -Unique)
    if ($listenerIds.Count -ne 1) {
        throw "Port 4200 has multiple listeners. Check the existing processes before starting Main."
    }

    $server = Get-CimInstance Win32_Process -Filter "ProcessId=$($listenerIds[0])"
    $commandLine = ([string]$server.CommandLine).Replace('/', '\')
    if ($server.Name -ne 'node.exe' -or
        $commandLine.IndexOf($frontendPath, [StringComparison]::OrdinalIgnoreCase) -lt 0 -or
        $commandLine -notmatch '@angular\\+cli\\+bin\\+ng\.js"?\s+serve(?:\s|$)') {
        throw "Port 4200 is occupied by PID $($listenerIds[0]). It is not the project Angular server."
    }

    $page = Invoke-WebRequest -Uri 'http://localhost:4200/store' -UseBasicParsing -TimeoutSec 10
    if ($page.StatusCode -ne 200 -or $page.Content -notmatch '<app-root(?:\s|>)') {
        throw "The existing Angular server on port 4200 is not ready."
    }

    Write-Output "Reusing project Angular PID $($server.ProcessId)."
    Write-Output 'Local: http://localhost:4200/'
    exit 0
}

Set-Location -LiteralPath $frontendPath
& node $angularCli serve --host localhost --port 4200
exit $LASTEXITCODE
