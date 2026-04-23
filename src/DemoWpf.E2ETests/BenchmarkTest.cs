using System;
using System.Text.RegularExpressions;
using DemoWpf.E2ETests.Helpers;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace DemoWpf.E2ETests;

/// <summary>
/// End-to-end benchmark: launch exe → bridge ready → click "2M pts" →
/// đợi status "OK | gen ... transfer ... size ... MB" → parse số → assert thresholds.
///
/// Status format (xem MainViewModel.GenerateAndPushAsync):
///   "OK  |  gen 180 ms  |  transfer 45 ms  |  size 32.00 MB"
/// </summary>
public class BenchmarkTest
{
    private readonly ITestOutputHelper _output;
    public BenchmarkTest(ITestOutputHelper output) { _output = output; }

    private static readonly Regex StatusRegex = new(
        @"OK\s*\|\s*gen\s+(?<gen>\d+(?:\.\d+)?)\s*ms\s*\|\s*transfer\s+(?<transfer>\d+(?:\.\d+)?)\s*ms\s*\|\s*size\s+(?<size>\d+(?:\.\d+)?)\s*MB",
        RegexOptions.Compiled);

    [Fact]
    public void Benchmark2M_ClickReturnsMetricsWithinThresholds()
    {
        var app = Application.Launch(AppPath.ShellExe);
        try
        {
            using var automation = new UIA3Automation();
            var window = Retry.WhileNull(
                () => app.GetMainWindow(automation, TimeSpan.FromSeconds(1)),
                timeout: TimeSpan.FromSeconds(10)).Result;
            window.Should().NotBeNull();

            Screenshots.SaveWindow(window!, "03-before-click");

            // Đợi bridge ready
            // Đợi button "2M pts" enabled — signal thật của bridge ready
            // (DOMContentLoaded fire → CanExecute thành true).
            var button = Retry.WhileNull(() =>
                {
                    var b = window!.FindFirstDescendant(cf => cf.ByAutomationId("Benchmark2MButton"))?.AsButton();
                    return (b != null && b.IsEnabled) ? b : null;
                },
                timeout: TimeSpan.FromSeconds(30),
                interval: TimeSpan.FromMilliseconds(500)).Result;
            button.Should().NotBeNull("Benchmark2MButton phải enabled trong 30s (bridge DOM loaded)");
            _output.WriteLine($"Click button: {button.Name} (enabled={button.IsEnabled})");
            button.Invoke();

            Screenshots.SaveWindow(window, "04-clicked");

            // Đợi status đổi sang "OK | gen ..." (2M có thể mất 2-5s)
            string finalStatus = "";
            var ok = Retry.WhileFalse(() =>
                {
                    finalStatus = GetStatus(window);
                    return StatusRegex.IsMatch(finalStatus);
                },
                timeout: TimeSpan.FromSeconds(30),
                interval: TimeSpan.FromMilliseconds(500)).Result;

            _output.WriteLine($"Final status: {finalStatus}");
            ok.Should().BeTrue($"status phải match regex trong 30s, hiện: '{finalStatus}'");

            // Parse metrics
            var match = StatusRegex.Match(finalStatus);
            var gen      = double.Parse(match.Groups["gen"].Value);
            var transfer = double.Parse(match.Groups["transfer"].Value);
            var sizeMb   = double.Parse(match.Groups["size"].Value);

            _output.WriteLine($"gen={gen} ms · transfer={transfer} ms · size={sizeMb} MB");

            // uPlot render async qua requestAnimationFrame — chờ ~1-2 frame sau status update.
            System.Threading.Thread.Sleep(1500);
            Screenshots.SaveWindow(window, "05-rendered");

            // Thresholds theo DECISIONS.md (relaxed ×2 cho Debug + cold start):
            transfer.Should().BeLessThan(200, "SharedBuffer transfer zero-copy < 200ms (target DECISIONS <100ms)");
            sizeMb.Should().BeGreaterThan(10, "2M điểm × 16 bytes/pt phải > 10 MB");
            gen.Should().BeGreaterThan(0);
        }
        finally
        {
            app.Close();
            if (!app.HasExited) app.Kill();
        }
    }

    [Fact]
    public void GenerateAndPush_Small_ClickReturnsMetricsQuickly()
    {
        var app = Application.Launch(AppPath.ShellExe);
        try
        {
            using var automation = new UIA3Automation();
            var window = Retry.WhileNull(
                () => app.GetMainWindow(automation, TimeSpan.FromSeconds(1)),
                timeout: TimeSpan.FromSeconds(10)).Result!;

            // Đợi button enabled
            var btn = Retry.WhileNull(() =>
                {
                    var b = window.FindFirstDescendant(cf => cf.ByAutomationId("GeneratePushButton"))?.AsButton();
                    return (b != null && b.IsEnabled) ? b : null;
                },
                timeout: TimeSpan.FromSeconds(30)).Result;
            btn.Should().NotBeNull();

            // Default: Series=1, Points=100_000 - click Generate + Push
            btn!.Invoke();

            string finalStatus = "";
            var ok = Retry.WhileFalse(() =>
                {
                    finalStatus = GetStatus(window);
                    return StatusRegex.IsMatch(finalStatus);
                },
                timeout: TimeSpan.FromSeconds(15)).Result;

            _output.WriteLine($"100k status: {finalStatus}");
            ok.Should().BeTrue();

            var match = StatusRegex.Match(finalStatus);
            double.Parse(match.Groups["transfer"].Value).Should().BeLessThan(100, "100k điểm transfer < 100ms");
        }
        finally
        {
            app.Close();
            if (!app.HasExited) app.Kill();
        }
    }

    private static string GetStatus(Window window)
        => window.FindFirstDescendant(cf => cf.ByAutomationId("StatusText"))?.AsLabel().Text ?? "";
}
