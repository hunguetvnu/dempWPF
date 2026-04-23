using System;
using System.Diagnostics;
using DemoWpf.E2ETests.Helpers;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using FlaUI.UIA3;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace DemoWpf.E2ETests;

/// <summary>
/// Smoke test: launch DemoWpf.Shell.exe, verify main window + toolbar
/// elements tồn tại qua AutomationId, screenshot, đóng sạch.
/// </summary>
public class SmokeTest
{
    private readonly ITestOutputHelper _output;
    public SmokeTest(ITestOutputHelper output) { _output = output; }

    [Fact]
    public void Launch_AppShowsMainWindowAndToolbarElements()
    {
        var app = Application.Launch(AppPath.ShellExe);
        try
        {
            using var automation = new UIA3Automation();

            // Đợi main window xuất hiện (tối đa 10s)
            var window = Retry.WhileNull(
                () => app.GetMainWindow(automation, TimeSpan.FromSeconds(1)),
                timeout: TimeSpan.FromSeconds(10),
                interval: TimeSpan.FromMilliseconds(300)).Result;

            window.Should().NotBeNull("main window phải xuất hiện trong 10s");
            window!.Title.Should().Contain("019_Demo_WPF");
            _output.WriteLine($"Main window: {window.Title} ({window.BoundingRectangle})");

            // Verify toolbar elements qua AutomationId
            var seriesInput    = window.FindFirstDescendant(cf => cf.ByAutomationId("SeriesCountInput"));
            var pointsInput    = window.FindFirstDescendant(cf => cf.ByAutomationId("PointCountInput"));
            var generateButton = window.FindFirstDescendant(cf => cf.ByAutomationId("GeneratePushButton"));
            var benchmarkBtn   = window.FindFirstDescendant(cf => cf.ByAutomationId("Benchmark2MButton"));
            var statusText     = window.FindFirstDescendant(cf => cf.ByAutomationId("StatusText"));

            seriesInput   .Should().NotBeNull("SeriesCountInput AutomationId");
            pointsInput   .Should().NotBeNull("PointCountInput AutomationId");
            generateButton.Should().NotBeNull("GeneratePushButton AutomationId");
            benchmarkBtn  .Should().NotBeNull("Benchmark2MButton AutomationId");
            statusText    .Should().NotBeNull("StatusText AutomationId");

            // Bridge thật sự ready = Benchmark2MButton IsEnabled (CanExecute:
            // !_busy && _bridge.IsReady, flip qua ReadyChanged → DOMContentLoaded).
            var ready = Retry.WhileFalse(() =>
                {
                    var b = window.FindFirstDescendant(cf => cf.ByAutomationId("Benchmark2MButton"))?.AsButton();
                    return b != null && b.IsEnabled;
                },
                timeout: TimeSpan.FromSeconds(30),
                interval: TimeSpan.FromMilliseconds(500));
            var finalStatus = window.FindFirstDescendant(cf => cf.ByAutomationId("StatusText"))?.AsLabel().Text ?? "";
            _output.WriteLine($"Bridge ready (button enabled): {ready.Result} · status: '{finalStatus}'");

            Screenshots.SaveWindow(window, "02-launched-ready");

            ready.Result.Should().BeTrue("Benchmark2MButton phải enabled trong 30s (= bridge DOM loaded)");
        }
        finally
        {
            app.Close();
            if (!app.HasExited) app.Kill();
        }
    }
}
