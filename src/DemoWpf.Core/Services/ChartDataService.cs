using System;
using System.Threading;
using System.Threading.Tasks;
using DemoWpf.Core.Bridge;
using DemoWpf.Schema;             // FlatBuffers generated namespace
using FlatBuffers = Google.FlatBuffers;

namespace DemoWpf.Core.Services;

public sealed class ChartDataService : IChartDataService
{
    public Task<ReadOnlyMemory<byte>> GenerateFlatBufferAsync(
        int seriesCount, int pointCount, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var builder = new FlatBuffers.FlatBufferBuilder(
                initialSize: Math.Max(1024, seriesCount * pointCount * 16));

            var seriesOffsets = new FlatBuffers.Offset<Series>[seriesCount];
            var rng = new Random(42);

            for (int s = 0; s < seriesCount; s++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Sinh values trước (thứ tự xuôi), sau đó write vector theo thứ tự ngược.
                var ys = new double[pointCount];
                double v = 0;
                for (int i = 0; i < pointCount; i++)
                {
                    v += (rng.NextDouble() - 0.5) * 2.0;   // random walk
                    ys[i] = v;
                }

                // Build Points vector (struct Point { x:double; y:double; }) — reverse order
                Series.StartPointsVector(builder, pointCount);
                for (int i = pointCount - 1; i >= 0; i--)
                {
                    Point.CreatePoint(builder, X: i, Y: ys[i]);
                }
                var pointsVec = builder.EndVector();

                var nameOff = builder.CreateString($"Series-{s + 1}");
                Series.StartSeries(builder);
                Series.AddName(builder, nameOff);
                Series.AddPoints(builder, pointsVec);
                seriesOffsets[s] = Series.EndSeries(builder);
            }

            var seriesVec = ChartMessage.CreateSeriesVector(builder, seriesOffsets);
            ChartMessage.StartChartMessage(builder);
            ChartMessage.AddSeries(builder, seriesVec);
            ChartMessage.AddGeneratedAtUnixMs(builder, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            var msg = ChartMessage.EndChartMessage(builder);
            ChartMessage.FinishChartMessageBuffer(builder, msg);   // ghi file identifier "CHRT"

            return (ReadOnlyMemory<byte>)builder.SizedByteArray();
        }, cancellationToken);
    }
}
