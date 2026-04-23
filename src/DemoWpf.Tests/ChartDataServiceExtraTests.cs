using System;
using System.Threading;
using System.Threading.Tasks;
using DemoWpf.Core.Services;
using DemoWpf.Schema;
using FluentAssertions;
using Xunit;
using FlatBuffers = Google.FlatBuffers;

namespace DemoWpf.Tests;

public class ChartDataServiceExtraTests
{
    [Fact]
    public async Task Generate_ZeroPoints_StillEmitsValidBuffer()
    {
        var svc = new ChartDataService();

        var buf = await svc.GenerateFlatBufferAsync(seriesCount: 1, pointCount: 0);

        buf.Length.Should().BeGreaterThan(0);

        var bb = new FlatBuffers.ByteBuffer(buf.ToArray());
        ChartMessage.ChartMessageBufferHasIdentifier(bb).Should().BeTrue();
        var msg = ChartMessage.GetRootAsChartMessage(bb);
        msg.SeriesLength.Should().Be(1);
        msg.Series(0)!.Value.PointsLength.Should().Be(0);
    }

    [Fact]
    public async Task Generate_Cancelled_ThrowsOperationCanceled()
    {
        var svc = new ChartDataService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Func<Task> act = async () => await svc.GenerateFlatBufferAsync(
            seriesCount: 3, pointCount: 1_000_000, cancellationToken: cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Generate_SeriesNames_FollowConvention()
    {
        var svc = new ChartDataService();
        var buf = await svc.GenerateFlatBufferAsync(seriesCount: 3, pointCount: 10);

        var bb = new FlatBuffers.ByteBuffer(buf.ToArray());
        var msg = ChartMessage.GetRootAsChartMessage(bb);
        msg.SeriesLength.Should().Be(3);
        for (int i = 0; i < 3; i++)
        {
            msg.Series(i)!.Value.Name.Should().StartWith("Series-");
        }
    }

    [Fact]
    public async Task Generate_PointsAreMonotonicInX()
    {
        var svc = new ChartDataService();
        var buf = await svc.GenerateFlatBufferAsync(seriesCount: 1, pointCount: 500);

        var bb = new FlatBuffers.ByteBuffer(buf.ToArray());
        var msg = ChartMessage.GetRootAsChartMessage(bb);
        var series = msg.Series(0)!.Value;

        double prev = double.NegativeInfinity;
        for (int i = 0; i < series.PointsLength; i++)
        {
            var pt = series.Points(i)!.Value;
            ((double)pt.X).Should().BeGreaterThanOrEqualTo(prev);
            prev = pt.X;
        }
    }
}
