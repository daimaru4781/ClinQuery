using ClinQuery.Api.Models;

namespace ClinQuery.Api.Data;

/// <summary>数値の並びから、最小・最大・中央値とヒストグラムを作る。DB を使わないのでテストしやすい。</summary>
public static class Distribution
{
    public sealed record Summary(decimal? Min, decimal? Max, decimal? Median, IReadOnlyList<HistogramBin> Bins);

    public static Summary Summarize(IReadOnlyList<decimal> values, int targetBins = 20)
    {
        if (values.Count == 0)
        {
            return new Summary(null, null, null, []);
        }

        var sorted = values.Order().ToArray();
        return new Summary(sorted[0], sorted[^1], Median(sorted), Histogram(sorted, targetBins));
    }

    /// <summary>並べ替え済みの値の中央値（偶数個なら真ん中2つの平均）。</summary>
    public static decimal Median(IReadOnlyList<decimal> sorted)
    {
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }

    /// <summary>
    /// 区切りがきりのよい数（0.2 や 5 など）になるヒストグラム。
    /// 本数はおおよそ targetBins 本（区切りを丸めるので、少し増減する）。
    /// </summary>
    public static IReadOnlyList<HistogramBin> Histogram(IReadOnlyList<decimal> sorted, int targetBins = 20)
    {
        if (sorted.Count == 0)
        {
            return [];
        }

        var min = sorted[0];
        var max = sorted[^1];
        if (min == max)
        {
            return [new HistogramBin(min, max, sorted.Count)];
        }

        var width = NiceWidth((max - min) / targetBins);
        var start = Math.Floor(min / width) * width;
        var binCount = (int)Math.Floor((max - start) / width) + 1;

        var counts = new int[binCount];
        foreach (var value in sorted)
        {
            var index = Math.Min((int)Math.Floor((value - start) / width), binCount - 1);
            counts[index]++;
        }

        return counts
            .Select((count, i) => new HistogramBin(start + i * width, start + (i + 1) * width, count))
            .ToArray();
    }

    /// <summary>raw 以上で、1・2・2.5・5 × 10のべき乗 のうち最も小さい数。</summary>
    public static decimal NiceWidth(decimal raw)
    {
        var exponent = Math.Floor(Math.Log10((double)raw));
        var magnitude = (decimal)Math.Pow(10, exponent);
        if (magnitude == 0)
        {
            return raw;
        }

        var fraction = raw / magnitude;
        var nice = fraction switch
        {
            <= 1m => 1m,
            <= 2m => 2m,
            <= 2.5m => 2.5m,
            <= 5m => 5m,
            _ => 10m,
        };
        return nice * magnitude;
    }
}
