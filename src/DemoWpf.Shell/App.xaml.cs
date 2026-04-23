using System;
using System.Windows;
using DemoWpf.Core.Bridge;
using DemoWpf.Core.Services;
using DemoWpf.Shell.Services;
using DemoWpf.Shell.ViewModels;
using DemoWpf.Shell.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DemoWpf.Shell;

/// <summary>
/// Entry point WPF app. Config DI + khởi MainWindow.
/// </summary>
public partial class App : Application
{
    private IServiceProvider? _services;

    public static IServiceProvider Services =>
        ((App)Current)._services
        ?? throw new InvalidOperationException("DI container chưa init");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _services = ConfigureServices();

        var mw = _services.GetRequiredService<MainWindow>();
        mw.Show();
    }

    private static IServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        services.AddLogging(b =>
        {
            b.AddDebug();
            b.SetMinimumLevel(LogLevel.Information);
        });

        // Core services
        services.AddSingleton<IChartDataService, ChartDataService>();
        services.AddSingleton<IWebChartBridge, WebView2ChartBridge>();

        // ViewModels
        services.AddSingleton<MainViewModel>();

        // Views
        services.AddSingleton<MainWindow>();

        return services.BuildServiceProvider();
    }
}
