#
# Build toàn bộ: Angular → copy wwwroot → build WPF Release.
# Chạy trên Windows: .\scripts\build-all.ps1 [-Configuration Release] [-Framework net48]
#
param(
    [ValidateSet('Debug','Release')] [string]$Configuration = 'Release',
    [ValidateSet('net48','net8.0-windows')] [string]$Framework = 'net48'
)

# Force console UTF-8 (PS 5.1 default là CP1258/CP437 → mojibake tiếng Việt)
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$OutputEncoding           = [System.Text.Encoding]::UTF8

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    Write-Host "=== 1/3 Angular build ===" -ForegroundColor Cyan
    Push-Location (Join-Path $root 'web\demo-chart')
    if (-not (Test-Path 'node_modules')) { npm ci }
    npm run build
    Pop-Location

    Write-Host "=== 2/3 Copy wwwroot ===" -ForegroundColor Cyan
    & (Join-Path $root 'scripts\copy-web-assets.ps1') -Clean

    Write-Host "=== 3/3 Build WPF ($Configuration, $Framework) ===" -ForegroundColor Cyan
    Push-Location (Join-Path $root 'src')
    dotnet restore DemoWpf.sln
    dotnet build DemoWpf.sln -c $Configuration -f $Framework
    Pop-Location

    Write-Host "=== Build OK ===" -ForegroundColor Green
    Write-Host "Run: dotnet run --project src\DemoWpf.Shell -c $Configuration -f $Framework"
}
finally {
    Pop-Location
}
