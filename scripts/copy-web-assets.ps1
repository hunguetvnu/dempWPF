#
# Copy Angular dist/ sang src/DemoWpf.Shell/wwwroot để WebView2 serve qua app.local
# Chạy trên Windows PowerShell từ root repo hoặc từ src/.
#
# Usage: .\scripts\copy-web-assets.ps1 [-Clean]
#
param(
    [switch]$Clean
)

# Force console UTF-8 (PS 5.1 default là CP1258/CP437 → mojibake tiếng Việt)
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$OutputEncoding           = [System.Text.Encoding]::UTF8

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root 'web\demo-chart\dist\demo-chart\browser'
$dest = Join-Path $root 'src\DemoWpf.Shell\wwwroot'

if (-not (Test-Path $dist)) {
    throw "Chưa có Angular build. Chạy trước: cd web\demo-chart && npm ci && npm run build"
}

if ($Clean -and (Test-Path $dest)) {
    Write-Host "Clean $dest" -ForegroundColor DarkGray
    Remove-Item -Recurse -Force $dest
}
if (-not (Test-Path $dest)) {
    New-Item -ItemType Directory -Path $dest | Out-Null
}

Write-Host "Copy $dist -> $dest" -ForegroundColor Cyan
Copy-Item -Path (Join-Path $dist '*') -Destination $dest -Recurse -Force

Write-Host "Done. Files:" -ForegroundColor Green
Get-ChildItem $dest | Format-Table Name, Length
