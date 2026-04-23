using System;
using System.IO;
using System.Windows;
using DemoWpf.Shell.Services;
using DemoWpf.Shell.ViewModels;
using Microsoft.Web.WebView2.Core;

namespace DemoWpf.Shell.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly WebView2ChartBridge _bridge;

    public MainWindow(MainViewModel vm, DemoWpf.Core.Bridge.IWebChartBridge bridge)
    {
        InitializeComponent();
        _vm = vm;
        _bridge = (WebView2ChartBridge)bridge;
        DataContext = _vm;
    }

    private async void WebView_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            // UserDataFolder: %LOCALAPPDATA%\DemoWpf\WebView2
            var userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DemoWpf", "WebView2");
            Directory.CreateDirectory(userDataFolder);

            var env = await CoreWebView2Environment.CreateAsync(userDataFolder: userDataFolder);
            await WebView.EnsureCoreWebView2Async(env);

            var core = WebView.CoreWebView2
                ?? throw new InvalidOperationException("CoreWebView2 null sau EnsureCoreWebView2Async");

            // Virtual host mapping: app.local → <exe_dir>/wwwroot/
            var wwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
            if (!Directory.Exists(wwwroot))
            {
                MessageBox.Show(
                    "Thư mục wwwroot/ chưa tồn tại. Build Angular trước: " +
                    "`cd web/demo-chart && npm run build` rồi copy sang " + wwwroot,
                    "Missing wwwroot", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            core.SetVirtualHostNameToFolderMapping(
                hostName: "app.local",
                folderPath: wwwroot,
                accessKind: CoreWebView2HostResourceAccessKind.Allow);

            // Wire bridge với CoreWebView2
            _bridge.AttachTo(core);

            // Bật DevTools (Ctrl+Shift+I hoặc F12) ở mọi build để debug chart
            core.Settings.AreDevToolsEnabled = true;
#if DEBUG
            core.OpenDevToolsWindow();
#endif

            // Hash routing để tránh 404 khi F5/navigate
            WebView.CoreWebView2.Navigate("https://app.local/index.html#/");

            _vm.SetStatus("WebView2 sẵn sàng.");
        }
        catch (Exception ex)
        {
            var logPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DemoWpf", "webview2-init-error.log");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.WriteAllText(logPath, DateTime.UtcNow.ToString("o") + "\n" + ex);
            MessageBox.Show("Init WebView2 thất bại — chi tiết ở:\n" + logPath + "\n\n" + ex.Message,
                "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
