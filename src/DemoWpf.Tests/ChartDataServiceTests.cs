using System.Threading;
using System.Threading.Tasks;
using DemoWpf.Core.Services;
using DemoWpf.Schema;
using FluentAssertions;
using Xunit;
using FlatBuffers = Google.FlatBuffers;

namespace DemoWpf.Tests;

public class ChartDataServiceTests
{
    [Fact]
    public async Task Generate_ThenReadBack_MatchesCountsAndIdentifier()
    {
        var svc = new ChartDataService();

        var buf = await svc.GenerateFlatBufferAsync(
            seriesCount: 2, pointCount: 100, cancellationToken: CancellationToken.None);

        buf.Length.Should().BeGreaterThan(0);

        var bb = new FlatBuffers.ByteBuffer(buf.ToArray());
        ChartMessage.ChartMessageBufferHasIdentifier(bb).Should().BeTrue();
        var msg = ChartMessage.GetRootAsChartMessage(bb);
        msg.SeriesLength.Should().Be(2);
        msg.Series(0)!.Value.PointsLength.Should().Be(100);
        msg.Series(1)!.Value.Name.Should().StartWith("Series-");
    }

    [Theory]
    [InlineData(1, 1_000)]
    [InlineData(3, 10_000)]
    public async Task Generate_ScaleTest(int seriesCount, int pointCount)
    {
        var svc = new ChartDataService();
        var buf = await svc.GenerateFlatBufferAsync(seriesCount, pointCount);

        // Mỗi điểm 16 bytes (2 double). Kèm overhead header + strings.
        var expectedMin = seriesCount * pointCount * 16;
        buf.Length.Should().BeGreaterThanOrEqualTo(expectedMin);
    }
}
