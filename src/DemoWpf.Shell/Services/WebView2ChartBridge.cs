using System;
using System.Buffers;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using DemoWpf.Core.Bridge;
using Microsoft.Web.WebView2.Core;
using Microsoft.Extensions.Logging;

namespace DemoWpf.Shell.Services;

/// <summary>
/// Implement IWebChartBridge bằng WebView2.
/// Ưu tiên <see cref="CoreWebView2.PostSharedBufferToScript"/> (zero-copy) khi có;
/// fallback <see cref="CoreWebView2.PostWebMessageAsJson"/> với base64 khi không.
/// </summary>
public sealed class WebView2ChartBridge : IWebChartBridge, IDisposable
{
    private readonly ILogger<WebView2ChartBridge> _logger;
    private CoreWebView2? _core;
    private bool _ready;

    public WebView2ChartBridge(ILogger<WebView2ChartBridge> logger)
    {
        _logger = logger;
    }

    public bool IsReady => _ready;
    public event EventHandler? ReadyChanged;

    /// <summary>Gọi khi CoreWebView2 đã init xong.</summary>
    public void AttachTo(CoreWebView2 core)
    {
        _core = core;
        core.DOMContentLoaded += (_, _) =>
        {
            _ready = true;
            ReadyChanged?.Invoke(this, EventArgs.Empty);
            _logger.LogInformation("Bridge ready (DOMContentLoaded).");
        };
        // Cho phép JS gọi lại (không bắt buộc — demo chủ yếu 1 chiều)
        core.AddHostObjectToScript("host", new HostInteropObject());
    }

    public async Task SendChartAsync(ReadOnlyMemory<byte> flatBuffer, CancellationToken cancellationToken = default)
    {
        if (_core is null) throw new InvalidOperationException("Bridge chưa Attach");

        // WebView2 COM STA: toàn bộ API CoreWebView2SharedBuffer (CreateSharedBuffer / OpenStream /
        // PostSharedBufferToScript) PHẢI gọi trên UI thread. Gọi OpenStream ngoài UI thread sẽ
        // throw `Unable to cast to ...Raw.ICoreWebView2SharedBuffer` (đã thử tách thread 2026-04-21,
        // E2E fail → revert).
        //
        // Hậu quả: 2M điểm = 32MB copy chạy trên UI thread. Đo thực tế ~10-30ms, UI không visibly
        // freeze. Nếu sau này cần tối ưu thêm: chunk copy + Dispatcher.Yield() giữa các chunk.
        var ui = Application.Current?.Dispatcher
            ?? throw new InvalidOperationException("Dispatcher null");

        await ui.InvokeAsync(() => PostToScript(flatBuffer));
        cancellationToken.ThrowIfCancellationRequested();
    }

    private void PostToScript(ReadOnlyMemory<byte> flatBuffer)
    {
        if (_core is null) return;

        try
        {
            // Zero-copy transfer qua shared memory — WebView2 ≥ 1.0.1901.
            // KHÔNG dispose buffer ngay: JS parse async, cần alive tới lần post kế tiếp.
            var shared = _core.Environment.CreateSharedBuffer((ulong)flatBuffer.Length);

            using (var stream = shared.OpenStream())
            {
                var arr = ArrayPool<byte>.Shared.Rent(flatBuffer.Length);
                try
                {
                    flatBuffer.Span.CopyTo(arr);
                    stream.Write(arr, 0, flatBuffer.Length);
                }
                finally { ArrayPool<byte>.Shared.Return(arr); }
            }

            _core.PostSharedBufferToScript(
                sharedBuffer: shared,
                access: CoreWebView2SharedBufferAccess.ReadOnly,
                additionalDataAsJson: "{\"kind\":\"chart.fb\",\"schema\":\"chart.fbs\",\"version\":1}");

            _previousShared?.Dispose();
            _previousShared = shared;
        }
        catch (NotImplementedException)
        {
            _logger.LogWarning("SharedBuffer không khả dụng — fallback PostWebMessage base64");
            var b64 = Convert.ToBase64String(flatBuffer.ToArray());
            _core.PostWebMessageAsJson("{\"kind\":\"chart.fb\",\"payload\":\"" + b64 + "\"}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "PostSharedBufferToScript thất bại");
            throw;
        }
    }

    private CoreWebView2SharedBuffer? _previousShared;

    public void Dispose()
    {
        _ready = false;
        _previousShared?.Dispose();
        _previousShared = null;
    }
}

/// <summary>
/// Object JS truy cập qua <c>window.chrome.webview.hostObjects.host</c>
/// Chưa dùng — sẵn cho future interop 2 chiều.
/// </summary>
[System.Runtime.InteropServices.ComVisible(true)]
public sealed class HostInteropObject
{
    public string Ping() => "pong";
}
