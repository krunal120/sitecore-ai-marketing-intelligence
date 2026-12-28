param(
    [string]$OutputRoot = "",
    [string]$ApiBaseUrl = "https://analytics-api.yourdomain.local",
    [switch]$SkipNpmCi
)

$ErrorActionPreference = "Stop"
$RepoRoot = Resolve-Path (Join-Path $PSScriptRoot "..\..")
if ([string]::IsNullOrWhiteSpace($OutputRoot)) {
    $OutputRoot = Join-Path $RepoRoot "publish"
}
$ApiOut = Join-Path $OutputRoot "api"
$FrontendOut = Join-Path $OutputRoot "frontend"
$DbOut = Join-Path $OutputRoot "database"

Write-Host "Publishing Sitecore AI Marketing Intelligence Platform to $OutputRoot ..." -ForegroundColor Cyan

New-Item -ItemType Directory -Force -Path $ApiOut, $FrontendOut, $DbOut | Out-Null

# 1. Publish ASP.NET Core API
Push-Location (Join-Path $RepoRoot "backend")
try {
    dotnet test --configuration Release
    if ($LASTEXITCODE -ne 0) { throw "Backend unit tests failed." }

    dotnet publish "src/SitecoreIntelligence.Api/SitecoreIntelligence.Api.csproj" -c Release -o $ApiOut --no-restore
    if ($LASTEXITCODE -ne 0) { throw "Backend publish failed." }

    Copy-Item (Join-Path $RepoRoot "deploy\iis\api-web.config") (Join-Path $ApiOut "web.config") -Force
    New-Item -ItemType Directory -Force -Path (Join-Path $ApiOut "logs") | Out-Null

    # Generate idempotent SQL migration script for DBA / VM database provisioning
    dotnet tool restore
    dotnet ef migrations script --idempotent --project "src/SitecoreIntelligence.Infrastructure" --startup-project "src/SitecoreIntelligence.Api" -o (Join-Path $DbOut "SitecoreIntelligence_Idempotent.sql")
    if ($LASTEXITCODE -ne 0) { throw "EF Core SQL script generation failed." }
}
finally {
    Pop-Location
}

# 2. Build Next.js Frontend (Standalone)
Push-Location (Join-Path $RepoRoot "frontend")
try {
    if (-not $SkipNpmCi) {
        npm ci
        if ($LASTEXITCODE -ne 0) { throw "npm ci failed." }
    }

    $env:NEXT_PUBLIC_API_BASE_URL = $ApiBaseUrl
    npm run build
    if ($LASTEXITCODE -ne 0) { throw "Next.js build failed." }

    Copy-Item -Recurse -Force ".next\standalone\*" $FrontendOut
    New-Item -ItemType Directory -Force -Path (Join-Path $FrontendOut ".next\static") | Out-Null
    Copy-Item -Recurse -Force ".next\static\*" (Join-Path $FrontendOut ".next\static")
    if (Test-Path "public") {
        New-Item -ItemType Directory -Force -Path (Join-Path $FrontendOut "public") | Out-Null
        Copy-Item -Recurse -Force "public\*" (Join-Path $FrontendOut "public")
    }
    Copy-Item (Join-Path $RepoRoot "deploy\iis\frontend-reverse-proxy-web.config") (Join-Path $FrontendOut "web.config") -Force
}
finally {
    Pop-Location
}

Write-Host "Publish completed successfully!" -ForegroundColor Green
Write-Host "  API Artifact:      $ApiOut"
Write-Host "  Frontend Artifact: $FrontendOut"
Write-Host "  Database Script:   $DbOut\SitecoreIntelligence_Idempotent.sql"
