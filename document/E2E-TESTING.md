# E2E TESTING — 019_Demo_WPF

> End-to-end test bằng **FlaUI** (Windows UI Automation v3) chạy thật `DemoWpf.Shell.exe`, click nút, đọc status bar, assert metric. 3 test PASS ~18s tổng, tự lưu screenshot vào `document/images/e2e/` — chính là các ảnh embed ở dưới.

## 1. Kiến trúc test

```
┌──────────── DemoWpf.E2ETests (xUnit + FlaUI.UIA3) ──────────────┐
│                                                                  │
│  Launch(exe) ──▶ UIA3Automation.GetMainWindow()                  │
│        │                                                          │
│        ├─▶ FindFirstDescendant(ByAutomationId)                   │
│        │     • SeriesCountInput   (TextBox)                      │
│        │     • PointCountInput    (TextBox)                      │
│        │     • GeneratePushButton (Button)                       │
│        │     • Benchmark2MButton  (Button)                       │
│        │     • StatusText         (TextBlock)                    │
│        │                                                          │
│        ├─▶ Retry.WhileNull(button.IsEnabled)  (bridge ready)     │
│        ├─▶ button.Invoke()                    (click)            │
│        ├─▶ Retry(Regex match StatusText)      (wait result)      │
│        └─▶ Capture.Element(window).ToFile()   (PNG snapshot)     │
│                                                                  │
│  Inside the exe: WebView2 + Angular + uPlot (không bị UIA3      │
│  automate trực tiếp — xem §7 CDP optional).                      │
└──────────────────────────────────────────────────────────────────┘
```

**Tool chọn**:
- **FlaUI.UIA3** (NuGet `FlaUI.UIA3` v4.0.0): .NET wrapper cho Windows UI Automation v3 API. Embed thẳng vào xUnit — không cần WinAppDriver server, không Appium. Tự maintain (WinAppDriver Microsoft archive 2024).
- **AutomationId** gắn vào XAML via `AutomationProperties.AutomationId="..."` — lookup ổn định hơn match by name/text (đỡ flaky khi đổi UI).

## 2. Setup — 1 project xUnit mới

Cấu trúc folder:
```
src/DemoWpf.E2ETests/
  DemoWpf.E2ETests.csproj     net48, x64, xUnit + FlaUI.UIA3
  xunit.runner.json           shadowCopy=false (để Assembly.Location trỏ bin thật)
  Helpers/
    Screenshots.cs            AppPath resolver + Capture.Element → document/images/e2e/
  SmokeTest.cs                1 test: launch → find UI → close
  BenchmarkTest.cs            2 test: click 2M + click Generate/small
```

csproj key parts:
```xml
<TargetFramework>net48</TargetFramework>
<PlatformTarget>x64</PlatformTarget>     <!-- khớp với Shell.exe x64 -->
<Prefer32Bit>false</Prefer32Bit>

<PackageReference Include="FlaUI.UIA3" Version="4.0.0" />
<PackageReference Include="xunit" Version="2.9.0" />
```

xunit.runner.json:
```json
{ "shadowCopy": false, "parallelizeTestCollections": false }
```

**Vì sao cần `shadowCopy: false`?** vstest mặc định shadow-copy test DLL vào temp dir → `Assembly.Location` / `AppContext.BaseDirectory` trỏ temp → path navigate lên không tới `src/DemoWpf.Shell/bin/Release/net48/DemoWpf.Shell.exe`. Tắt shadow-copy thì path tính từ bin gốc.

**Vì sao `parallelizeTestCollections: false`?** Mỗi test launch exe riêng — chạy song song sẽ có 2 cửa sổ cùng vùng màn hình, UI Automation target window sai.

## 3. AutomationId gắn vào XAML

File `src/DemoWpf.Shell/Views/MainWindow.xaml`:
```xml
<Window ... AutomationProperties.AutomationId="MainWindow">
  ...
  <TextBox AutomationProperties.AutomationId="SeriesCountInput"  ... />
  <TextBox AutomationProperties.AutomationId="PointCountInput"   ... />
  <Button  AutomationProperties.AutomationId="GeneratePushButton" ... />
  <Button  AutomationProperties.AutomationId="Benchmark2MButton"  ... />
  <TextBlock AutomationProperties.AutomationId="StatusText"       ... />
</Window>
```

## 4. Flow 1 — Smoke test (launch + find UI)

**Mục đích**: verify exe khởi động, main window xuất hiện, tất cả element có thể lookup qua AutomationId, bridge WebView2 ready.

```csharp
[Fact]
public void Launch_AppShowsMainWindowAndToolbarElements()
{
    var app = Application.Launch(AppPath.ShellExe);
    using var automation = new UIA3Automation();

    var window = Retry.WhileNull(
        () => app.GetMainWindow(automation, TimeSpan.FromSeconds(1)),
        timeout: TimeSpan.FromSeconds(10)).Result;

    window.Title.Should().Contain("019_Demo_WPF");

    // Verify 5 AutomationId
    var ids = new[] { "SeriesCountInput", "PointCountInput",
                      "GeneratePushButton", "Benchmark2MButton", "StatusText" };
    foreach (var id in ids)
        window.FindFirstDescendant(cf => cf.ByAutomationId(id))
              .Should().NotBeNull($"AutomationId '{id}' phải tồn tại");

    // Bridge ready = Benchmark2MButton enabled (DOMContentLoaded fire)
    var ready = Retry.WhileFalse(() =>
        window.FindFirstDescendant(cf => cf.ByAutomationId("Benchmark2MButton"))
              ?.AsButton().IsEnabled == true,
        timeout: TimeSpan.FromSeconds(30)).Result;
    ready.Should().BeTrue();

    Screenshots.SaveWindow(window, "02-launched-ready");
    app.Close();
}
```

**Key insight**: `"WebView2 sẵn sàng"` status được set ngay sau `Navigate()` (sync), chưa phải thật sự ready. Signal thật là button enabled — CanExecute của `RelayCommand` flip sau `_bridge.ReadyChanged` (từ `CoreWebView2.DOMContentLoaded`).

## 5. Flow 2 — 2M benchmark end-to-end

**Mục đích**: click nút "2M pts (×1)", đợi status update với metric, parse số, assert thresholds theo `DECISIONS.md`.

```csharp
private static readonly Regex StatusRegex = new(
    @"OK\s*\|\s*gen\s+(?<gen>\d+(?:\.\d+)?)\s*ms\s*\|\s*transfer\s+(?<transfer>\d+(?:\.\d+)?)\s*ms\s*\|\s*size\s+(?<size>\d+(?:\.\d+)?)\s*MB",
    RegexOptions.Compiled);

[Fact]
public void Benchmark2M_ClickReturnsMetricsWithinThresholds()
{
    var app = Application.Launch(AppPath.ShellExe);
    using var automation = new UIA3Automation();
    var window = Retry.WhileNull(
        () => app.GetMainWindow(automation, TimeSpan.FromSeconds(1)),
        timeout: TimeSpan.FromSeconds(10)).Result!;

    Screenshots.SaveWindow(window, "03-before-click");

    // Đợi button enabled (= bridge DOM loaded)
    var button = Retry.WhileNull(() =>
        {
            var b = window.FindFirstDescendant(cf => cf.ByAutomationId("Benchmark2MButton"))?.AsButton();
            return (b != null && b.IsEnabled) ? b : null;
        },
        timeout: TimeSpan.FromSeconds(30)).Result!;

    button.Invoke();  // <<< click
    Screenshots.SaveWindow(window, "04-clicked");

    // Status đổi sang "OK | gen ... transfer ... size ..." trong 30s
    string finalStatus = "";
    Retry.WhileFalse(() =>
        {
            finalStatus = window.FindFirstDescendant(cf => cf.ByAutomationId("StatusText"))!
                                .AsLabel().Text;
            return StatusRegex.IsMatch(finalStatus);
        },
        timeout: TimeSpan.FromSeconds(30)).Result.Should().BeTrue();

    var match = StatusRegex.Match(finalStatus);
    var gen      = double.Parse(match.Groups["gen"].Value);
    var transfer = double.Parse(match.Groups["transfer"].Value);
    var sizeMb   = double.Parse(match.Groups["size"].Value);

    System.Threading.Thread.Sleep(1500);     // uPlot RAF
    Screenshots.SaveWindow(window, "05-rendered");

    transfer.Should().BeLessThan(200);        // DECISIONS target <100ms, relaxed ×2 cho cold start
    sizeMb.Should().BeGreaterThan(10);        // 2M × 16 bytes/pt > 10 MB
    app.Close();
}
```

## 6. Screenshots — luồng thực tế

### 6.1. App launched, bridge ready

![02-launched-ready](images/e2e/02-launched-ready.png)

- Toolbar: Series=1, Points/Series=100000, nút `Generate + Push`, `2M pts (×1)` (đã enabled sau DOMContentLoaded).
- Status bar phải: `Đang khởi động...` (chưa click gì).
- WebView2 area đang load Angular bundle `app.local/index.html#/` — screenshot chụp tại moment button enabled.

### 6.2. Trước khi click (state = idle, bridge ready)

![03-before-click](images/e2e/02-launched-ready.png)

### 6.3. Vừa click "2M pts (×1)"

![04-clicked](images/e2e/04-clicked.png)

- Status bar đổi sang `Sinh 1×2,000,000 điểm...` trong pha `ChartDataService.GenerateFlatBufferAsync` (Task.Run → ThreadPool, ~250ms).

### 6.4. Sau khi render xong — status bar có metric

![05-rendered](images/e2e/05-rendered.png)

- **WPF status bar**: `OK | gen 287 ms | transfer 67 ms | size 30.52 MB` ✓
- **Angular chart header**: `Points: 2,528 | Parse: 142 ms | Downsample: 20 ms | Render: 0 ms`
  - Angular nhận FlatBuffer qua SharedBuffer → 2,000,000 điểm
  - LTTB downsample JS-side → **2,528 điểm** (≈ canvas width 1280 × 2)
  - Parse 142ms (deserialize FlatBuffer)
  - Downsample 20ms (LTTB)
  - Render 0ms — **chart canvas blank** (known issue, xem §9)

## 7. Metrics thực đo được (E2E, Release build, Win10 1809+)

| Metric | Value | Target (DECISIONS) | Pass |
|---|---|---|---|
| `gen` (sinh 2M × `Point{double,double}` + build FlatBuffer) | 212-287 ms | — | — |
| `transfer` (`PostSharedBufferToScript` zero-copy) | **64-69 ms** | < 100 ms | ✅ |
| `size` (FlatBuffer raw) | 30.52 MB | ≈ 32 MB expected | ✅ |
| `parse` JS (deserialize FlatBuffer typed accessors) | 142-152 ms | — | — |
| `downsample` JS (LTTB 2M → ~canvas_width × 2) | 20-25 ms | — | — |
| `render` uPlot canvas | **0 ms (bug)** | < 300 ms | ❌ (xem §9) |

## 8. Chạy E2E

### Locally
```powershell
cd src
dotnet build DemoWpf.sln -c Release
dotnet test DemoWpf.E2ETests -c Release --no-build --logger "console;verbosity=detailed"
```

Kỳ vọng:
```
Passed SmokeTest.Launch_AppShowsMainWindowAndToolbarElements        [~4s]
Passed BenchmarkTest.GenerateAndPush_Small_ClickReturnsMetricsQuickly [~5s]
Passed BenchmarkTest.Benchmark2M_ClickReturnsMetricsWithinThresholds  [~6s]
Total: 3 passed, Duration: ~18s
```

Lưu ý:
- **Không minimize cửa sổ** khi E2E chạy — FlaUI screenshot `Capture.Element(window)` cần window visible. Nếu cửa sổ bị che, screenshot sẽ chụp content bên dưới.
- **Một lần 1 instance exe**: nhiều instance cùng chạy sẽ khiến `app.GetMainWindow()` lấy nhầm. `parallelizeTestCollections: false` trong `xunit.runner.json` đã prevent song song trong cùng xUnit run, nhưng đừng launch exe thủ công khi đang run test.

### CI (nếu Windows runner có sẵn)
`.gitlab-ci.yml` thêm job:
```yaml
e2e-windows:
  stage: test
  tags: [windows, gui]      # runner có session desktop (không headless)
  script:
    - dotnet build src/DemoWpf.sln -c Release
    - dotnet test src/DemoWpf.E2ETests -c Release --no-build --logger "trx"
  artifacts:
    paths:
      - document/images/e2e/    # screenshot là artifact review
      - '**/TestResults/*.trx'
    when: always
```

**Caveat**: Windows runner cần **interactive session** (desktop), không phải service-mode — FlaUI cần thật sự có Windows UI thread để render window + UIA3 callback work. GitLab Runner install with `--run-as-service` không chạy được E2E. Xem `9-GitLab-Runner-Windows.md` §Interactive mode.

## 9. Known issues

### 9.1. Canvas blank (Render: 0 ms trong Angular metric)

**Triệu chứng**: screenshot `05-rendered.png` — status WPF đúng (`OK | gen ... transfer ... size ...`), Angular header báo Points 2528 + Parse 142ms + Downsample 20ms, nhưng **canvas hiển thị trống** và `Render: 0 ms`.

**Triage**:
- Data đã vào JS (Points=2528 chứng tỏ parse + LTTB chạy).
- Legend row `□ series-1: --` xuất hiện → uPlot component khởi tạo có series định nghĩa.
- `Render: 0 ms` = metric không đo được hoặc RAF callback không trigger `requestAnimationFrame`.

**Nguyên nhân nghi ngờ** (chưa xác thực):
1. uPlot series color default blend với background (dark uPlot canvas + stroke color dark) — chart có vẽ nhưng invisible.
2. Y-axis auto-scale fit range quá rộng (random walk 2M điểm → min/max cực kỳ lớn) → line bị nén ra viền.
3. Canvas `width=0` lúc `setData()` gọi (layout chưa compute) → uPlot skip paint.
4. `Render` metric không được update (code tracker sai, log 0 mặc định).

**Hành động tiếp**: debug qua DevTools (`Ctrl+Shift+I` khi app chạy manually) để inspect uPlot canvas element — có `<path>` / canvas pixel data không. Out-of-scope cho E2E task hiện tại; tracked như bug độc lập.

### 9.2. FlaUI + DPI scaling

Nếu máy chạy display scale ≠ 100%, `BoundingRectangle` coordinates có thể lệch so với screenshot pixel. Workaround: set `DPI awareness` trong test qua `[SetDpiAware]` attribute hoặc manifest. Hiện test chạy 100% scale nên chưa gặp.

## 10. WebView2 CDP (optional, chưa triển khai)

Để automate **phần Angular inside WebView2** (click DOM element, inspect canvas pixel, xác minh bug §9.1), có thể:
1. Enable remote-debugging-port khi tạo env:
   ```csharp
   var opts = new CoreWebView2EnvironmentOptions {
       AdditionalBrowserArguments = "--remote-debugging-port=9222"
   };
   var env = await CoreWebView2Environment.CreateAsync(null, userDataFolder, opts);
   ```
2. Test code connect Playwright (hoặc chuyên dụng CDP client):
   ```csharp
   using var pw = await Playwright.CreateAsync();
   var browser = await pw.Chromium.ConnectOverCDPAsync("http://localhost:9222");
   var page = browser.Contexts[0].Pages[0];
   await page.Locator("uplot canvas").ScreenshotAsync(...);
   // Pixel comparison / count non-bg pixels
   ```
3. CLI flag `--e2e-debug-port` để bật trong test-only mode, không ship cho client.

Chưa triển khai vì current FlaUI-only E2E đã đáp ứng 80% ca dùng (click + status readback). CDP chỉ cần khi cần **verify visual content** hoặc **scrap Angular console log**.

## 11. So sánh với các tool UI automation khác

| Tool | WPF click | WebView2 inside | Setup | Maintain |
|---|---|---|---|---|
| **FlaUI.UIA3** (chosen) | ✅ | ❌ (chỉ native WPF tree) | NuGet | Active |
| WinAppDriver | ✅ | ❌ | Server ngoài, Appium proto | **Archived** 2024 |
| Playwright + CDP | ❌ (chỉ WebView2 content) | ✅ | Playwright.NET NuGet | Active |
| Selenium WebView2 | ❌ | ✅ (qua Edge driver) | driver binary | Active |
| Coded UI Tests | ✅ | ❌ | VS Enterprise only | **Deprecated** VS2019 |
| UIA v2 (native COM) | ✅ | ❌ | verbose | legacy |

**Khuyến nghị**: hybrid **FlaUI (WPF shell) + Playwright CDP (Angular content)** cho full-stack E2E. Hiện mới có phần FlaUI.

## 12. File changed log

- `src/DemoWpf.sln` — thêm project entry `DemoWpf.E2ETests`.
- `src/DemoWpf.E2ETests/DemoWpf.E2ETests.csproj` (mới).
- `src/DemoWpf.E2ETests/xunit.runner.json` (mới).
- `src/DemoWpf.E2ETests/Helpers/Screenshots.cs` (mới) — Screenshots + AppPath.
- `src/DemoWpf.E2ETests/SmokeTest.cs` (mới).
- `src/DemoWpf.E2ETests/BenchmarkTest.cs` (mới) — 2 test (2M + small).
- `src/DemoWpf.Shell/Views/MainWindow.xaml` — thêm 5 `AutomationProperties.AutomationId`.
- `document/images/e2e/*.png` — 4 screenshot auto-generated by test.
- `document/E2E-TESTING.md` — doc này.
