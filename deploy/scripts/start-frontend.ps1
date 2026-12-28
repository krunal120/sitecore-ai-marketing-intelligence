param(
    [int]$Port = 3000,
    [string]$Hostname = "127.0.0.1"
)

$ErrorActionPreference = "Stop"
$env:PORT = "$Port"
$env:HOSTNAME = $Hostname
$env:NODE_ENV = "production"

Write-Host "Starting Next.js standalone server on http://${Hostname}:${Port} ..."
node "$PSScriptRoot\server.js"
