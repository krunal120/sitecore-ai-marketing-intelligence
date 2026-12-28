param(
    [string]$EnvFile = ""
)

$ErrorActionPreference = "Stop"
$RepoRoot = Resolve-Path (Join-Path $PSScriptRoot "..\..")
if ([string]::IsNullOrWhiteSpace($EnvFile)) {
    $EnvFile = Join-Path $PSScriptRoot ".env.staging"
}
$ExampleFile = Join-Path $PSScriptRoot ".env.staging.example"

if (-not (Test-Path $EnvFile)) {
    Copy-Item $ExampleFile $EnvFile
    $bytes = New-Object byte[] 48
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $jwtKey = [Convert]::ToBase64String($bytes)
    (Get-Content $EnvFile) -replace "Jwt__SecretKey=AUTO_GENERATE_ON_FIRST_RUN", "Jwt__SecretKey=$jwtKey" | Set-Content $EnvFile
    Write-Host "Created $EnvFile with a generated JWT key. Add your Gemini__ApiKey there if needed." -ForegroundColor Yellow
}

# Load key=value pairs from .env.staging into current process environment
Get-Content $EnvFile | ForEach-Object {
    $line = $_.Trim()
    if ([string]::IsNullOrWhiteSpace($line) -or $line.StartsWith("#")) { return }
    $parts = $line.Split("=", 2)
    if ($parts.Length -eq 2) {
        [Environment]::SetEnvironmentVariable($parts[0].Trim(), $parts[1].Trim(), "Process")
    }
}

# Auto-load Sitecore read-only connections & xConnect if SITECORE_CONFIG_PATH exists
$scConfig = $env:SITECORE_CONFIG_PATH
if (-not [string]::IsNullOrWhiteSpace($scConfig) -and (Test-Path $scConfig)) {
    [xml]$connXml = Get-Content $scConfig
    $map = @{
        "reporting"                      = "Sitecore__ReportingConnectionString"
        "master"                         = "Sitecore__MasterConnectionString"
        "web"                            = "Sitecore__WebConnectionString"
        "xconnect.collection"            = "Sitecore__XConnectUrl"
        "xconnect.collection.certificate"= "Sitecore__XConnectCertificateThumbprint"
    }
    foreach ($entry in $map.GetEnumerator()) {
        $val = ($connXml.connectionStrings.add | Where-Object { $_.name -eq $entry.Key }).connectionString
        if (-not [string]::IsNullOrWhiteSpace($val)) {
            [Environment]::SetEnvironmentVariable($entry.Value, $val, "Process")
        }
    }
    Write-Host "Loaded Sitecore connection settings from $scConfig" -ForegroundColor Green
}

$apiPort = if ($env:API_PORT) { $env:API_PORT } else { "5050" }
$fePort  = if ($env:FRONTEND_PORT) { $env:FRONTEND_PORT } else { "3000" }
$apiDir  = Join-Path $RepoRoot "publish\api"
$feDir   = Join-Path $RepoRoot "publish\frontend"

if (-not (Test-Path (Join-Path $apiDir "SitecoreIntelligence.Api.dll"))) {
    throw "publish\api not found. Run .\deploy\scripts\publish-all.ps1 -ApiBaseUrl `"http://localhost:$apiPort`" first."
}
if (-not (Test-Path (Join-Path $feDir "server.js"))) {
    throw "publish\frontend\server.js not found. Run .\deploy\scripts\publish-all.ps1 -ApiBaseUrl `"http://localhost:$apiPort`" first."
}

Write-Host "Starting Backend API on http://0.0.0.0:$apiPort ..." -ForegroundColor Cyan
Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd '$apiDir'; dotnet SitecoreIntelligence.Api.dll --urls 'http://0.0.0.0:$apiPort'"

Write-Host "Starting Next.js Frontend on http://0.0.0.0:$fePort ..." -ForegroundColor Cyan
Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd '$feDir'; `$env:PORT='$fePort'; `$env:HOSTNAME='0.0.0.0'; `$env:NODE_ENV='production'; node server.js"

Write-Host "Both services launched! Open http://localhost:$fePort in your browser." -ForegroundColor Green
