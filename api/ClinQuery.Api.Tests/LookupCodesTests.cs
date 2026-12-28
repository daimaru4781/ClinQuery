using ClinQuery.Api.Data;

namespace ClinQuery.Api.Tests;   // ほかのテストファイルと同じ namespace に

public class LookupCodesTests
{
    [Fact]
    public void 前後の空白と重複を取り除く()
    {
        var ok = LookupCodes.TryParse(" a , b ,a,,", out var codes, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Equal(new[] { "a", "b" }, codes);
    }

    [Theory]
    [InlineData(",,")]
    [InlineData(" , ")]
    public void コードが1つもなければエラー(string input)
    {
        var ok = LookupCodes.TryParse(input, out _, out var error);

        Assert.False(ok);
        Assert.Equal("codes にコードが入っていません。", error);
    }

    [Fact]
    public void 五十個ちょうどは通り_五十一個はエラー()
    {
        string Codes(int n) => string.Join(",", Enumerable.Range(1, n).Select(i => $"c{i}"));

        Assert.True(LookupCodes.TryParse(Codes(50), out _, out _));
        Assert.False(LookupCodes.TryParse(Codes(51), out _, out var error));
        Assert.Equal("codes は50個までです。", error);
    }

    [Fact]
    public void 六十四文字は通り_六十五文字はエラー()
    {
        Assert.True(LookupCodes.TryParse(new string('x', 64), out _, out _));
        Assert.False(LookupCodes.TryParse(new string('x', 65), out _, out var error));
        Assert.Equal("コードが長すぎます。", error);
    }
}