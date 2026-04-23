using System;
using System.Threading;
using System.Threading.Tasks;

namespace DemoWpf.Core.Services;

/// <summary>
/// Sinh / cung cấp data series để push sang Angular chart.
/// </summary>
public interface IChartDataService
{
    /// <summary>Sinh random series có <paramref name="pointCount"/> điểm trên mỗi series.</summary>
    Task<ReadOnlyMemory<byte>> GenerateFlatBufferAsync(
        int seriesCount,
        int pointCount,
        CancellationToken cancellationToken = default);
}
