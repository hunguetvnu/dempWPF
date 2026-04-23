using System;
using System.Linq;
using DemoWpf.Core.Bridge;
using FluentAssertions;
using Xunit;

namespace DemoWpf.Tests;

public class DownsamplerTests
{
    [Fact]
    public void Lttb_XYLengthMismatch_Throws()
    {
        var xs = new double[] { 0, 1, 2 };
        var ys = new double[] { 0, 1 };

        Action act = () => Downsampler.Lttb(xs, ys, threshold: 2);

        act.Should().Throw<ArgumentException>().WithMessage("*length mismatch*");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Lttb_ThresholdTooLow_ReturnsCopy(int threshold)
    {
        var xs = new double[] { 0, 1, 2, 3, 4 };
        var ys = new double[] { 0, 1, 0, 1, 0 };

        var result = Downsampler.Lttb(xs, ys, threshold);

        result.Length.Should().Be(xs.Length * 2);
        result[0].Should().Be(0);
        result[1].Should().Be(0);
        result[8].Should().Be(4);
        result[9].Should().Be(0);
    }

    [Fact]
    public void Lttb_EmptyInput_ReturnsEmpty()
    {
        var xs = Array.Empty<double>();
        var ys = Array.Empty<double>();

        var result = Downsampler.Lttb(xs, ys, threshold: 10);

        result.Should().BeEmpty();
    }


    [Fact]
    public void Lttb_InputSmallerThanThreshold_ReturnsCopy()
    {
        var xs = new double[] { 0, 1, 2, 3 };
        var ys = new double[] { 0, 1, 0, 1 };

        var result = Downsampler.Lttb(xs, ys, threshold: 10);

        result.Length.Should().Be(8); // xy xen kẽ = 4×2
        result[0].Should().Be(0); result[1].Should().Be(0);
        result[6].Should().Be(3); result[7].Should().Be(1);
    }

    [Fact]
    public void Lttb_PreservesFirstAndLastPoint()
    {
        var xs = Enumerable.Range(0, 10_000).Select(i => (double)i).ToArray();
        var rng = new Random(42);
        var ys = xs.Select(_ => rng.NextDouble() * 100).ToArray();

        var result = Downsampler.Lttb(xs, ys, threshold: 500);

        // xy xen kẽ, index 0 = điểm đầu X
        result[0].Should().Be(xs[0]);
        result[1].Should().Be(ys[0]);
        result[result.Length - 2].Should().Be(xs[xs.Length - 1]);
        result[result.Length - 1].Should().Be(ys[ys.Length - 1]);
    }

    [Fact]
    public void Lttb_DownsampleSize_EqualsThreshold()
    {
        var xs = Enumerable.Range(0, 5_000).Select(i => (double)i).ToArray();
        var ys = xs.Select(x => Math.Sin(x / 50.0)).ToArray();

        var result = Downsampler.Lttb(xs, ys, threshold: 250);

        (result.Length / 2).Should().Be(250);
    }
}
