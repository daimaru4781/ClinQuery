using ClinQuery.Api.Data;

namespace ClinQuery.Api.Tests;

public class DistributionTests
{
    [Fact]
    public void 値がなければ空()
    {
        var summary = Distribution.Summarize([]);

        Assert.Null(summary.Min);
        Assert.Null(summary.Median);
        Assert.Empty(summary.Bins);
    }

    [Fact]
    public void 中央値は奇数個なら真ん中_偶数個なら真ん中2つの平均()
    {
        Assert.Equal(3m, Distribution.Summarize([5m, 1m, 3m]).Median);
        Assert.Equal(2.5m, Distribution.Summarize([4m, 1m, 2m, 3m]).Median);
    }

    [Fact]
    public void すべて同じ値なら1本にまとめる()
    {
        var bins = Distribution.Histogram([7m, 7m, 7m]);

        var bin = Assert.Single(bins);
        Assert.Equal(3, bin.Count);
    }

    [Theory]
    [InlineData(0.13, 0.2)]
    [InlineData(0.2, 0.2)]
    [InlineData(2.3, 2.5)]
    [InlineData(4, 5)]
    [InlineData(7, 10)]
    [InlineData(37, 50)]
    public void 区切りはきりのよい数にする(double raw, double expected)
    {
        Assert.Equal((decimal)expected, Distribution.NiceWidth((decimal)raw));
    }

    [Fact]
    public void HbA1cのような値は0_2刻みになる()
    {
        decimal[] values = [5.0m, 5.4m, 6.1m, 7.0m, 7.0m, 9.0m];

        var bins = Distribution.Histogram(values);

        Assert.Equal(0.2m, bins[0].To - bins[0].From);
        Assert.Equal(5.0m, bins[0].From);
        Assert.Equal(values.Length, bins.Sum(b => b.Count));

        // 7.0 は「7.0 以上 7.2 未満」の箱に入る
        Assert.Equal(2, bins.Single(b => b.From == 7.0m).Count);

        // 最大値 9.0 も最後の箱に入る
        Assert.Equal(1, bins[^1].Count);
        Assert.True(bins[^1].From <= 9.0m);
    }

    [Fact]
    public void どの値もちょうど1本に数える()
    {
        var values = Enumerable.Range(0, 101).Select(i => (decimal)i).ToArray();

        var bins = Distribution.Histogram(values);

        Assert.Equal(101, bins.Sum(b => b.Count));
        Assert.Equal(5m, bins[0].To - bins[0].From);
        Assert.Equal(21, bins.Count);
    }
}
