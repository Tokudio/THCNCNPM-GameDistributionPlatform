#requires -Version 5.1
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$frontend = Join-Path $repo 'frontend'
$solution = Join-Path $repo 'backend/GameDistributionPlatform.sln'
$webApi = Join-Path $repo 'backend/src/GameDistributionPlatform.WebApi'
$project = Join-Path $webApi 'GameDistributionPlatform.WebApi.csproj'
$dotnet = (Get-Command dotnet.exe -CommandType Application | Select-Object -First 1).Source
$node = (Get-Command node.exe -CommandType Application | Select-Object -First 1).Source
$npm = (Get-Command npm.cmd -CommandType Application | Select-Object -First 1).Source

$sdkVersion = & $dotnet --version
if ($LASTEXITCODE -ne 0 -or $sdkVersion -notmatch '^10\.') { throw 'Cần .NET 10 SDK.' }
$nodeVersion = & $node --version
if ($LASTEXITCODE -ne 0 -or $nodeVersion -notmatch '^v(20\.(19|[2-9]\d)|22\.(1[2-9]|[2-9]\d)|24\.\d+)\.') {
    throw 'Angular 21 cần Node 20.19+, 22.12+ hoặc 24.x.'
}
$npmVersion = & $npm --version
if ($LASTEXITCODE -ne 0) { throw 'Không đọc được phiên bản npm.' }
if (-not (Test-Path -LiteralPath (Join-Path $frontend 'node_modules/.bin/ng.cmd') -PathType Leaf)) {
    throw 'Thiếu Angular CLI cục bộ. Chạy npm ci trong frontend trước khi đóng gói.'
}
Write-Host ".NET SDK $sdkVersion, Node $nodeVersion, npm $npmVersion"

$artifactRoot = Join-Path $repo 'artifacts'
$releaseRoot = Join-Path $artifactRoot 'local-demo'
foreach ($folder in @($artifactRoot, $releaseRoot)) {
    if (Test-Path -LiteralPath $folder) {
        $existing = Get-Item -LiteralPath $folder
        if (-not $existing.PSIsContainer -or ($existing.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Thư mục artifacts phải là thư mục thực trong workspace.'
        }
    } else {
        New-Item -ItemType Directory -Path $folder | Out-Null
    }
}

# Dùng thư mục riêng cho mỗi lượt để không xóa bản phát hành cũ hoặc ghi đè tiến trình đang chạy.
$releaseId = [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssZ') + '-' + [Guid]::NewGuid().ToString('N').Substring(0, 8)
$release = Join-Path $releaseRoot $releaseId
$work = Join-Path $artifactRoot "build/local-demo-$releaseId"
$angularOutput = Join-Path $work 'angular'
$compiled = Join-Path $work 'dotnet'
$app = Join-Path $release 'app'

Push-Location $frontend
try {
    & $npm run build -- --configuration production --output-path $angularOutput
    if ($LASTEXITCODE -ne 0) { throw 'Angular Production Build thất bại.' }
} finally {
    Pop-Location
}

$indexes = @(Get-ChildItem -LiteralPath $angularOutput -Filter 'index.html' -Recurse -File)
if ($indexes.Count -ne 1) { throw 'Cần đúng một index.html trong Angular browser output.' }
$browser = $indexes[0].Directory.FullName
$browserFiles = @(Get-ChildItem -LiteralPath $browser -Recurse -File)
if (-not ($browserFiles.Name -match '\.js$') -or -not ($browserFiles.Name -match '\.css$')) {
    throw 'Angular browser output thiếu JS hoặc CSS.'
}
if ($browserFiles.Name -match '\.(map|zip|pfx|pem|key)$|^\.env($|\.)') {
    throw 'Angular browser output chứa file không được phát hành.'
}
$bundleText = @($browserFiles | Where-Object Extension -in '.js','.css','.html' | ForEach-Object FullName)
if (Select-String -LiteralPath $bundleText -Pattern 'Jwt[:_]+SigningKey|ConnectionStrings[:_]|https?://(localhost|127\.0\.0\.1):\d+|sourceMappingURL=' -Quiet) {
    throw 'Angular bundle chứa cấu hình bí mật, endpoint local cố định hoặc source map reference.'
}

& $dotnet build $solution -c Release --artifacts-path $compiled -p:LocalDemoPublish=true
if ($LASTEXITCODE -ne 0) { throw '.NET Release Build thất bại.' }
& $dotnet publish $project -c Release --no-build --no-restore --self-contained false --artifacts-path $compiled -p:LocalDemoPublish=true -o $app
if ($LASTEXITCODE -ne 0) { throw '.NET Release Publish thất bại.' }

$webRoot = Join-Path $app 'wwwroot'
New-Item -ItemType Directory -Path $webRoot -Force | Out-Null
Get-ChildItem -LiteralPath $browser -Force | Copy-Item -Destination $webRoot -Recurse
$demoDirectory = New-Item -ItemType Directory -Path (Join-Path $app 'DemoPackages') -Force
$demoSource = Join-Path $webApi 'DemoPackages/demo-signal-path.zip'
$demoZip = Join-Path $demoDirectory.FullName 'demo-signal-path.zip'
Copy-Item -LiteralPath $demoSource -Destination $demoZip
$zipHash = (Get-FileHash -LiteralPath $demoZip -Algorithm SHA256).Hash
if ($zipHash -ne (Get-FileHash -LiteralPath $demoSource -Algorithm SHA256).Hash) { throw 'Demo ZIP không khớp với file nguồn.' }
if ((Get-Item -LiteralPath $demoZip).Length -gt 8MB) { throw 'Demo ZIP vượt giới hạn 8 MiB.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($demoZip)
try {
    if ($zip.Entries.Count -eq 0) { throw 'Demo ZIP không có nội dung.' }
} finally {
    $zip.Dispose()
}

foreach ($required in @('GameDistributionPlatform.WebApi.dll', 'GameDistributionPlatform.WebApi.runtimeconfig.json', 'wwwroot/index.html')) {
    if (-not (Test-Path -LiteralPath (Join-Path $app $required) -PathType Leaf)) {
        throw "Publish output thiếu $required."
    }
}
if (Get-ChildItem -LiteralPath $app -Recurse -Force | Where-Object {
    $_.Name -match '^(\.vs|obj|bin|appsettings\.Development\.json|secrets\.json|launchSettings\.json)$|\.(bak|mdf|ldf|pfx|pem|key|map)$|^\.env($|\.)'
}) { throw 'Publish output chứa file cấu hình Development, secret, cache hoặc database.' }

Set-Content -LiteralPath (Join-Path $app 'local-demo.release') -Value $releaseId -Encoding Ascii
Set-Content -LiteralPath (Join-Path $releaseRoot 'latest.txt') -Value $releaseId -Encoding Ascii
Write-Host "PASS Release package $app"
Write-Host "Demo ZIP SHA256 $zipHash"
