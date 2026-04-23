#
# Deliver: build Release net48 + stage bin + strip pdb/xml + zip for client.
#
# Lịch sử:
#   - Ban đầu script swap <TargetFrameworks>net48;net8.0-windows</TargetFrameworks>
#     <-> <TargetFramework>net48</TargetFramework> để strip .NET Core target trước deliver.
#   - Từ 2026-04-21 (chiều), csproj single-target net48 vĩnh viễn (xem DECISIONS.md).
#     Phần swap giữ no-op để legacy -Restore không break.
#   - Thêm full build + zip stage.
#
# Cách dùng:
#   .\scripts\deliver.ps1                # build Release + zip
#   .\scripts\deliver.ps1 -SkipBuild     # chỉ zip (build đã xong)
#   .\scripts\deliver.ps1 -Restore       # no-op (legacy flag)
#
param(
    [switch]$Restore,
    [switch]$SkipBuild
)

# Force console UTF-8 (PS 5.1 default là CP1258/CP437 → mojibake tiếng Việt)
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$OutputEncoding           = [System.Text.Encoding]::UTF8

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    # --- 1. Legacy csproj swap (no-op nếu đã single-target) ---
    $projects = @(
        (Join-Path $root 'src\DemoWpf.Shell\DemoWpf.Shell.csproj'),
        (Join-Path $root 'src\DemoWpf.Core\DemoWpf.Core.csproj'),
        (Join-Path $root 'src\DemoWpf.Tests\DemoWpf.Tests.csproj')
    )
    foreach ($proj in $projects) {
        if (-not (Test-Path $proj)) { continue }
        $content = Get-Content $proj -Raw
        if ($Restore) {
            $new = $content -replace '<TargetFramework>net48</TargetFramework>', '<TargetFrameworks>net48;net8.0-windows</TargetFrameworks>'
        } else {
            $new = $content -replace '<TargetFrameworks>net48;net8.0-windows</TargetFrameworks>', '<TargetFramework>net48</TargetFramework>'
        }
        if ($new -ne $content) {
            $new | Set-Content $proj -NoNewline
            Write-Host "Patched $proj" -ForegroundColor Green
        }
    }

    if ($Restore) {
        Write-Host "Restore mode: csproj đã patch nếu cần. Không build/zip. Done." -ForegroundColor Yellow
        return
    }

    # --- 2. Build Release net48 ---
    if (-not $SkipBuild) {
        Write-Host "`n=== Build Release net48 ===" -ForegroundColor Cyan
        & (Join-Path $root 'scripts\build-all.ps1') -Configuration Release
        if ($LASTEXITCODE -ne 0) { throw "build-all.ps1 failed exit=$LASTEXITCODE" }
    }

    # --- 3. Staging dir ---
    $stamp    = Get-Date -Format 'yyyyMMdd-HHmm'
    $stageDir = Join-Path $root "dist\DemoWpf-Release-net48-$stamp"
    if (Test-Path $stageDir) { Remove-Item -Recurse -Force $stageDir }
    New-Item -ItemType Directory -Force $stageDir | Out-Null

    $binDir   = Join-Path $root 'src\DemoWpf.Shell\bin\Release\net48'
    if (-not (Test-Path $binDir)) { throw "$binDir không tồn tại — build trước hoặc bỏ -SkipBuild" }

    Write-Host "`n=== Staging $stageDir ===" -ForegroundColor Cyan
    Copy-Item -Path (Join-Path $binDir '*') -Destination $stageDir -Recurse -Force

    # Xoá pdb và xmldoc cho bản deliver (client không cần)
    Get-ChildItem -Path $stageDir -Filter '*.pdb' -Recurse | Remove-Item -Force
    Get-ChildItem -Path $stageDir -Filter '*.xml' -Recurse |
        Where-Object { $_.Name -match '^(DemoWpf|Microsoft\.Extensions)' } |
        Remove-Item -Force

    # README ngắn cho end-user (ASCII để tránh encoding issue zip tool)
    $readme = @"
# DemoWpf - Quick Start

1. Windows 10 1809+ or Windows 11 already has .NET Framework 4.8 runtime.
2. Install WebView2 Evergreen runtime (one-time) if on Win10:
   https://developer.microsoft.com/en-us/microsoft-edge/webview2/
3. Extract zip, double-click DemoWpf.Shell.exe.
4. Click "2M pts" button to render >= 2,000,000 chart points.

No .NET Core / .NET 8 needed. No admin required.

Built: $(Get-Date -Format 'yyyy-MM-dd HH:mm') - net48 single-target
"@
    $readme | Set-Content (Join-Path $stageDir 'README-QUICKSTART.txt') -Encoding UTF8

    # --- 4. Zip ---
    $zipPath = Join-Path $root "dist\DemoWpf-Release-net48-$stamp.zip"
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }

    Write-Host "`n=== Compress zip ===" -ForegroundColor Cyan
    Compress-Archive -Path (Join-Path $stageDir '*') -DestinationPath $zipPath -CompressionLevel Optimal

    $zipSize = [math]::Round((Get-Item $zipPath).Length / 1MB, 2)
    Write-Host "`n=== Deliver DONE ===" -ForegroundColor Green
    Write-Host "Zip:  $zipPath ($zipSize MB)" -ForegroundColor Green
    Write-Host "Stage: $stageDir" -ForegroundColor DarkGray
}
finally {
    Pop-Location
}
