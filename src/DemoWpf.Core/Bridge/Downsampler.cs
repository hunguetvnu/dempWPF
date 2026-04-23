using System;

namespace DemoWpf.Core.Bridge;

/// <summary>
/// Downsample theo thuật toán Largest-Triangle-Three-Buckets (LTTB).
/// Bảo toàn hình dạng tốt hơn min-max bucket khi render trên 1 screen width cố định.
///
/// Tham khảo: Steinarsson, S. (2013) "Downsampling Time Series for Visual Representation".
/// </summary>
public static class Downsampler
{
    /// <summary>
    /// LTTB: giảm <paramref name="src"/> xuống còn <paramref name="threshold"/> điểm.
    /// Input/output là mảng x,y xen kẽ (size = n*2 doubles).
    /// </summary>
    public static double[] Lttb(ReadOnlySpan<double> srcX, ReadOnlySpan<double> srcY, int threshold)
    {
        int n = srcX.Length;
        if (srcY.Length != n) throw new ArgumentException("X/Y length mismatch");
        if (threshold >= n || threshold <= 2)
        {
            var copy = new double[n * 2];
            for (int i = 0; i < n; i++) { copy[i*2] = srcX[i]; copy[i*2+1] = srcY[i]; }
            return copy;
        }

        var sampled = new double[threshold * 2];
        int sampledIdx = 0;

        // Luôn giữ điểm đầu
        sampled[sampledIdx++] = srcX[0];
        sampled[sampledIdx++] = srcY[0];

        double every = (double)(n - 2) / (threshold - 2);

        int a = 0;
        for (int i = 0; i < threshold - 2; i++)
        {
            // Tính điểm đại diện trung bình cho bucket kế tiếp (average point in next bucket)
            int avgRangeStart = (int)Math.Floor((i + 1) * every) + 1;
            int avgRangeEnd   = (int)Math.Floor((i + 2) * every) + 1;
            if (avgRangeEnd >= n) avgRangeEnd = n;

            int avgRangeLength = avgRangeEnd - avgRangeStart;
            double avgX = 0, avgY = 0;
            for (int j = avgRangeStart; j < avgRangeEnd; j++)
            {
                avgX += srcX[j];
                avgY += srcY[j];
            }
            avgX /= avgRangeLength;
            avgY /= avgRangeLength;

            // Tìm điểm tạo tam giác lớn nhất với a và (avgX, avgY)
            int rangeOffs  = (int)Math.Floor((i + 0) * every) + 1;
            int rangeTo    = (int)Math.Floor((i + 1) * every) + 1;

            double pointAX = srcX[a];
            double pointAY = srcY[a];

            double maxArea = -1;
            int nextA = rangeOffs;
            for (int j = rangeOffs; j < rangeTo; j++)
            {
                // area of triangle
                double area = Math.Abs(
                    (pointAX - avgX) * (srcY[j] - pointAY) -
                    (pointAX - srcX[j]) * (avgY - pointAY)
                ) * 0.5;
                if (area > maxArea)
                {
                    maxArea = area;
                    nextA = j;
                }
            }

            sampled[sampledIdx++] = srcX[nextA];
            sampled[sampledIdx++] = srcY[nextA];
            a = nextA;
        }

        // Luôn giữ điểm cuối
        sampled[sampledIdx++] = srcX[n - 1];
        sampled[sampledIdx++] = srcY[n - 1];

        return sampled;
    }
}
