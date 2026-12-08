#requires -Version 5.1
param(
    [ValidateRange(1024, 65535)] [int] $Port = 7443,
    [switch] $VerifyOnly
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
$handler = [Net.Http.HttpClientHandler]::new()
$handler.AllowAutoRedirect = $false
$handler.UseProxy = $false
$client = [Net.Http.HttpClient]::new($handler)
$client.BaseAddress = [Uri]"https://localhost:$Port/"
$client.Timeout = [TimeSpan]::FromSeconds(15)

function Read-LocalResponse([string] $Path, [string] $Token) {
    $request = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Get, $Path)
    try {
        if ($Token) { $request.Headers.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer', $Token) }
        $response = $client.SendAsync($request).GetAwaiter().GetResult()
        try {
            [pscustomobject]@{
                Status = [int]$response.StatusCode
                Type = $response.Content.Headers.ContentType.MediaType
                Cache = [string]$response.Headers.CacheControl
                Body = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
            }
        } finally { $response.Dispose() }
    } finally { $request.Dispose() }
}

function Assert-HttpStatus([string] $Path, [int] $Expected, $Response) {
    if ($Response.Status -ne $Expected) { throw "$Path trả $($Response.Status), cần $Expected." }
    Write-Host "PASS $Path ($Expected)"
}

try {
    $live = Read-LocalResponse '/health/live'
    Assert-HttpStatus '/health/live' 200 $live
    if ($live.Type -ne 'text/plain' -or $live.Body -cne 'Healthy' -or $live.Cache -notmatch 'no-store') {
        throw 'Liveness response không hợp lệ.'
    }

    $ready = Read-LocalResponse '/health/ready'
    $readyStatus = if ($VerifyOnly) { 503 } else { 200 }
    $readyBody = if ($VerifyOnly) { 'Unhealthy' } else { 'Healthy' }
    Assert-HttpStatus '/health/ready' $readyStatus $ready
    if ($ready.Type -ne 'text/plain' -or $ready.Body -cne $readyBody -or $ready.Cache -notmatch 'no-store') {
        throw 'Readiness response không hợp lệ.'
    }

    $indexResponse = Read-LocalResponse '/'
    Assert-HttpStatus '/' 200 $indexResponse
    if ($indexResponse.Type -ne 'text/html' -or $indexResponse.Body -notmatch '<app-root' -or $indexResponse.Cache -notmatch 'no-cache|no-store') {
        throw 'Trang Angular hoặc cache policy của index.html không hợp lệ.'
    }

    foreach ($pattern in @('src="(main-[^"]+\.js)"', 'href="(styles-[^"]+\.css)"')) {
        $asset = [regex]::Match($indexResponse.Body, $pattern).Groups[1].Value
        if (-not $asset) { throw 'Không tìm thấy Angular bundle trong index.html.' }
        $response = Read-LocalResponse "/$asset"
        Assert-HttpStatus "/$asset" 200 $response
        if ($response.Type -eq 'text/html' -or $response.Cache -notmatch 'immutable') { throw "Cache hoặc content type sai cho $asset." }
    }

    foreach ($route in @('/store/games', '/library', '/admin/orders')) {
        $response = Read-LocalResponse $route
        Assert-HttpStatus $route 200 $response
        if ($response.Type -ne 'text/html' -or $response.Body -ne $indexResponse.Body) { throw "SPA fallback sai tại $route." }
    }

    foreach ($missing in @('/api/v1/unknown-endpoint', '/health/unknown', '/missing.js', '/assets/missing', '/DemoPackages/demo-signal-path.zip')) {
        $response = Read-LocalResponse $missing
        Assert-HttpStatus $missing 404 $response
        if ($response.Type -eq 'text/html' -or $response.Body -match '<app-root') { throw "Fallback không đúng tại $missing." }
    }

    foreach ($protected in @('/api/v1/auth/me', '/api/v1/admin/dashboard/summary',
        '/api/v1/library/my/25408626-4e57-4cdf-ae05-f3abd1d2f341/download')) {
        $response = Read-LocalResponse $protected
        Assert-HttpStatus $protected 401 $response
        if ($response.Type -ne 'application/problem+json' -or $response.Cache -notmatch 'no-store') {
            throw "Thiếu ProblemDetails hoặc no-store tại $protected."
        }
    }

    $catalog = Read-LocalResponse '/api/v1/games?pageSize=1'
    if ($VerifyOnly) {
        Assert-HttpStatus '/api/v1/games (Verify)' 503 $catalog
        if ($catalog.Type -ne 'application/problem+json') { throw 'Verify phải báo database chưa sẵn sàng bằng ProblemDetails.' }
        Write-Host 'BLOCKED Catalog có dữ liệu, 403 của User, checkout và download có Ownership cần Demo Database.'
    } else {
        Assert-HttpStatus '/api/v1/games' 200 $catalog
        if ($catalog.Type -ne 'application/json' -or $catalog.Cache -notmatch 'no-store') { throw 'Catalog response không hợp lệ.' }
        if ($env:GDP_DEMO_SMOKE_USER_TOKEN) {
            $denied = Read-LocalResponse '/api/v1/admin/dashboard/summary' $env:GDP_DEMO_SMOKE_USER_TOKEN
            Assert-HttpStatus '/api/v1/admin/dashboard/summary (User)' 403 $denied
        } else {
            Write-Host 'BLOCKED Kiểm tra 403 cần GDP_DEMO_SMOKE_USER_TOKEN của User không có role Admin.'
        }
    }

    Write-Host 'PASS Local artifact smoke checks.'
} catch {
    throw "FAIL Local smoke checks. $($_.Exception.Message)"
} finally {
    $client.Dispose()
}
