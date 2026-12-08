#requires -Version 5.1
param(
    [ValidateRange(1024, 65535)] [int] $Port = 7443,
    [string] $AppPath,
    [switch] $VerifyOnly
)

$ErrorActionPreference = 'Stop'
if (-not $AppPath) {
    $releaseRoot = Join-Path $PSScriptRoot '../../artifacts/local-demo'
    $latest = Join-Path $releaseRoot 'latest.txt'
    if (-not (Test-Path -LiteralPath $latest -PathType Leaf)) { throw 'Chưa có Local Release. Chạy build.ps1 trước.' }
    $releaseId = (Get-Content -LiteralPath $latest -Raw).Trim()
    if ($releaseId -notmatch '^\d{8}T\d{6}Z-[0-9a-f]{8}$') { throw 'Release ID không hợp lệ.' }
    $AppPath = Join-Path $releaseRoot "$releaseId/app"
}
$app = (Resolve-Path -LiteralPath $AppPath).Path
foreach ($file in @('local-demo.release', 'GameDistributionPlatform.WebApi.dll', 'wwwroot/index.html', 'DemoPackages/demo-signal-path.zip')) {
    if (-not (Test-Path -LiteralPath (Join-Path $app $file) -PathType Leaf)) { throw "Artifact thiếu $file." }
}

if (-not $VerifyOnly -and [string]::IsNullOrWhiteSpace($env:ConnectionStrings__LocalDemo)) {
    throw 'BLOCKED Demo Database. Cần ConnectionStrings__LocalDemo cho GameDistributionPlatform_Demo đã được chuẩn bị.'
}
if ([string]::IsNullOrWhiteSpace($env:Jwt__SigningKey)) {
    throw 'Cần cấp Jwt__SigningKey từ cấu hình ngoài repository.'
}
if ([Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners().Port -contains $Port) {
    throw "Port $Port đang được sử dụng. Chọn port khác hoặc dừng đúng phiên demo của bạn."
}

$dotnet = (Get-Command dotnet.exe -CommandType Application | Select-Object -First 1).Source
& $dotnet dev-certs https --check --trust | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw 'BLOCKED HTTPS. Chưa tìm thấy certificate localhost đã trust. Xem hướng dẫn trong docs/phase-11.3.md.'
}

$mode = if ($VerifyOnly) { 'Verify' } else { 'Demo' }
$previousDotnetEnvironment = $env:DOTNET_ENVIRONMENT
$previousAspnetEnvironment = $env:ASPNETCORE_ENVIRONMENT
Push-Location $app
try {
    $env:DOTNET_ENVIRONMENT = 'Development'
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    Write-Host "Local $mode dự kiến tại https://localhost:$Port. Dùng Ctrl+C để dừng."
    & $dotnet (Join-Path $app 'GameDistributionPlatform.WebApi.dll') --LocalDemo:Mode $mode --LocalDemo:Port $Port
    if ($LASTEXITCODE -ne 0) { throw "Local $mode dừng với mã $LASTEXITCODE. Xem thông báo startup." }
} finally {
    $env:DOTNET_ENVIRONMENT = $previousDotnetEnvironment
    $env:ASPNETCORE_ENVIRONMENT = $previousAspnetEnvironment
    Pop-Location
}
