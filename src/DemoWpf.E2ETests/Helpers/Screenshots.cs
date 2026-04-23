using System;
using System.IO;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;

namespace DemoWpf.E2ETests.Helpers;

/// <summary>
/// Lưu screenshot vào document/images/e2e/ (relative to repo root) để embed
/// trực tiếp vào document/E2E-TESTING.md. Path được tính từ assembly location
/// navigate up qua bin/Release/net48/ → src/DemoWpf.E2ETests/ → repo root.
/// </summary>
public static class Screenshots
{
    private static readonly string _outDir = ResolveOutDir();

    private static string ResolveOutDir()
    {
        // AppContext.BaseDirectory = bin thật (xunit.runner.json shadowCopy=false).
        // asmDir = <repo>/src/DemoWpf.E2ETests/bin/Release/net48
        var asmDir = AppContext.BaseDirectory.TrimEnd('\\', '/');
        var repoRoot = Path.GetFullPath(Path.Combine(asmDir, "..", "..", "..", "..", ".."));
        var outDir = Path.Combine(repoRoot, "document", "images", "e2e");
        Directory.CreateDirectory(outDir);
        return outDir;
    }

    public static string SaveWindow(Window window, string stepName)
    {
        var path = Path.Combine(_outDir, stepName + ".png");
        Capture.Element(window).ToFile(path);
        Console.WriteLine($"[screenshot] {path}");
        return path;
    }

    public static string SaveScreen(string stepName)
    {
        var path = Path.Combine(_outDir, stepName + ".png");
        Capture.MainScreen().ToFile(path);
        Console.WriteLine($"[screenshot] {path}");
        return path;
    }

    public static string OutDir => _outDir;
}

/// <summary>
/// Resolve path tới DemoWpf.Shell.exe từ test assembly location.
/// </summary>
public static class AppPath
{
    public static string ShellExe
    {
        get
        {
            var asmDir = AppContext.BaseDirectory.TrimEnd('\\', '/');
            // E2ETests/bin/Release/net48 → ../../../../DemoWpf.Shell/bin/Release/net48/DemoWpf.Shell.exe
            var exe = Path.GetFullPath(Path.Combine(asmDir,
                "..", "..", "..", "..", "DemoWpf.Shell", "bin", "Release", "net48",
                "DemoWpf.Shell.exe"));
            if (!File.Exists(exe))
            {
                throw new FileNotFoundException(
                    $"DemoWpf.Shell.exe không tồn tại tại {exe}. " +
                    "Build Release trước: dotnet build DemoWpf.sln -c Release", exe);
            }
            return exe;
        }
    }
}
