# 019_Demo_WPF — Hybrid WPF + Angular (DU16)

Technical Assessment **DU16** — Hybrid desktop app kết hợp **WPF shell** và **Angular line chart** trong **WebView2**, mục tiêu render **≥ 2,000,000 điểm** mà UI vẫn mượt.

## Tech Stack

| Layer | Tech |
|---|---|
| Shell | C# WPF, .NET Framework 4.8 (single-target net48 từ 2026-04-21, drop net8.0-windows) |
| UI web | Angular 17+ standalone |
| Chart | uPlot (canvas, xử lý >1M điểm) |
| Bridge | WebView2 `CoreWebView2.SharedBuffer` + FlatBuffers |
| DI | `Microsoft.Extensions.DependencyInjection` |

## Cấu trúc

```
src/
  DemoWpf.Shell/          WPF .exe — MainWindow chứa WebView2
  DemoWpf.Core/           .dll Class Library — business logic, bridge, FlatBuffers
  DemoWpf.sln
web/
  demo-chart/             Angular app, build ra dist/ → copy sang Shell/wwwroot/
schemas/
  chart.fbs               FlatBuffers schema
tools/
  flatc/                  FlatBuffers compiler
document/
  ARCHITECTURE.md  BUILD-AND-RUN.md  CURRENT-STATUS.md
  DECISIONS.md  SESSION-HANDOFF.md
  WINDOWS-BUILD-FIXES.md   ← log 8 fix build Windows 2026-04-21
  RUN-GUIDE.md             ← hướng dẫn chạy đầy đủ từ clone → benchmark → deliver
```

## Build nhanh (Windows)

```powershell
# 1. Build Angular
cd web\demo-chart
npm ci
npm run build   # output: dist/demo-chart/

# 2. Copy assets sang Shell/wwwroot
.\scripts\copy-web-assets.ps1 -Clean

# 3. Build WPF (Visual Studio 2022 hoặc MSBuild)
cd src
dotnet restore DemoWpf.sln
dotnet build DemoWpf.sln -c Release

# 4. Test
dotnet test DemoWpf.sln -c Release --no-build

# 5. Run
dotnet run --project DemoWpf.Shell -c Release
# hoặc: src\DemoWpf.Shell\bin\Release\net48\DemoWpf.Shell.exe
```

Hoặc one-shot: `.\scripts\build-all.ps1 -Configuration Release`.

**Hướng dẫn đầy đủ** (clone → prereq → build → test → run → benchmark → deliver): `document/RUN-GUIDE.md`.

Liên quan: `document/BUILD-AND-RUN.md` (ref commands) · `document/WINDOWS-BUILD-FIXES.md` (log 8 fix Windows 2026-04-21).

## Deliverable

- Source code trên GitLab nội bộ `.21`: http://192.168.31.21/root/019_Demo_WPF
- Demo video: render 2M điểm + kéo/zoom mượt.

---

*Brief gốc*: `Technical Assessment_ Hybrid WPF-Angular Application - DU16.pdf`
