using System;
using System.Threading;
using System.Threading.Tasks;

namespace DemoWpf.Core.Bridge;

/// <summary>
/// Trừu tượng kênh gửi FlatBuffer binary từ WPF sang JS.
/// Shell sẽ inject adapter dùng WebView2 CoreWebView2 (PostSharedBuffer / PostWebMessage).
/// </summary>
public interface IWebChartBridge
{
    /// <summary>Đã sẵn sàng post (WebView2 CoreWebView2 đã init).</summary>
    bool IsReady { get; }

    event EventHandler? ReadyChanged;

    /// <summary>Gửi FlatBuffer binary sang JS, prefer SharedBuffer (zero-copy).</summary>
    Task SendChartAsync(ReadOnlyMemory<byte> flatBuffer, CancellationToken cancellationToken = default);
}
