using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using DemoWpf.Core.Bridge;
using DemoWpf.Core.Mvvm;
using DemoWpf.Core.Services;
using Microsoft.Extensions.Logging;

namespace DemoWpf.Shell.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private readonly IChartDataService _dataService;
    private readonly IWebChartBridge _bridge;
    private readonly ILogger<MainViewModel> _logger;

    private int _seriesCount = 1;
    private int _pointCount = 100_000;
    private string _statusText = "Đang khởi động…";
    private bool _busy;

    public MainViewModel(
        IChartDataService dataService,
        IWebChartBridge bridge,
        ILogger<MainViewModel> logger)
    {
        _dataService = dataService;
        _bridge = bridge;
        _logger = logger;

        GenerateAndPushCommand = new RelayCommand(
            async _ => await GenerateAndPushAsync(PointCount),
            _ => !_busy && _bridge.IsReady);

        BenchmarkCommand = new RelayCommand(
            async param =>
            {
                int n = Convert.ToInt32(param);
                await GenerateAndPushAsync(n);
            },
            _ => !_busy && _bridge.IsReady);

        _bridge.ReadyChanged += (_, _) =>
            Application.Current?.Dispatcher.Invoke(() =>
            {
                ((RelayCommand)GenerateAndPushCommand).RaiseCanExecuteChanged();
                ((RelayCommand)BenchmarkCommand).RaiseCanExecuteChanged();
            });
    }

    public int SeriesCount { get => _seriesCount; set => SetProperty(ref _seriesCount, value); }
    public int PointCount  { get => _pointCount;  set => SetProperty(ref _pointCount,  value); }
    public string StatusText { get => _statusText; set => SetProperty(ref _statusText, value); }

    public ICommand GenerateAndPushCommand { get; }
    public ICommand BenchmarkCommand { get; }

    public void SetStatus(string text) => StatusText = text;

    private async Task GenerateAndPushAsync(int pointsPerSeries)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var sw = Stopwatch.StartNew();
            StatusText = $"Sinh {SeriesCount}×{pointsPerSeries:N0} điểm…";
            var bytes = await _dataService.GenerateFlatBufferAsync(
                seriesCount: Math.Max(1, SeriesCount),
                pointCount: pointsPerSeries,
                cancellationToken: CancellationToken.None);

            var tGen = sw.Elapsed.TotalMilliseconds;
            sw.Restart();

            await _bridge.SendChartAsync(bytes);

            var tPost = sw.Elapsed.TotalMilliseconds;

            StatusText = string.Format(
                "OK  |  gen {0:F0} ms  |  transfer {1:F0} ms  |  size {2:F2} MB",
                tGen, tPost, bytes.Length / (1024.0 * 1024.0));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Generate/push failed");
            StatusText = "Lỗi: " + ex.Message;
        }
        finally
        {
            _busy = false;
        }
    }
}
