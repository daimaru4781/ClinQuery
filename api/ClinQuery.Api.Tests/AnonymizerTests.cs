using ClinQuery.Api.Data;
using ClinQuery.Api.Models;

namespace ClinQuery.Api.Tests;

public class AnonymizerTests
{
    private const string Secret = "test-secret-0123456789-abcdefghijklmnop";

    private static Dictionary<string, string?> Row(string id, string gender, string birthDate, int age, string? deathDate = null) => new()
    {
        ["id"] = id,
        ["gender"] = gender,
        ["birthDate"] = birthDate,
        ["age"] = age.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["conditionCount"] = "2",
        ["lastEncounterAt"] = "2024-07-30",
        ["deathDate"] = deathDate,
    };

    private static readonly string[] AllColumns = ["id", "gender", "birthDate", "age", "conditionCount", "lastEncounterAt", "deathDate"];

    [Fact]
    public void 設定がなければそのまま()
    {
        var rows = new[] { Row("p1", "女性", "1960-04-01", 66) };

        var result = Anonymizer.Apply(rows, AllColumns, null, null);

        Assert.Equal("p1", result.Rows[0]["id"]);
        Assert.Equal("1960-04-01", result.Rows[0]["birthDate"]);
        Assert.Equal(0, result.RemovedCount);
    }

    [Theory]
    [InlineData(DatePrecision.Day, "1960-04-01")]
    [InlineData(DatePrecision.Month, "1960-04")]
    [InlineData(DatePrecision.Year, "1960")]
    public void 日付の精度を落とす(DatePrecision precision, string expected)
    {
        Assert.Equal(expected, Anonymizer.TruncateDate("1960-04-01", precision));
        Assert.Null(Anonymizer.TruncateDate(null, precision));
    }

    [Theory]
    [InlineData("44", AgeGrouping.Exact, "44")]
    [InlineData("44", AgeGrouping.FiveYears, "40-44")]
    [InlineData("45", AgeGrouping.FiveYears, "45-49")]
    [InlineData("44", AgeGrouping.TenYears, "40-49")]
    [InlineData("0", AgeGrouping.TenYears, "0-9")]
    [InlineData("89", AgeGrouping.FiveYears, "85-89")]
    [InlineData("90", AgeGrouping.FiveYears, "90+")]
    [InlineData("103", AgeGrouping.TenYears, "90+")]
    public void 年齢を区分にする_90歳以上はまとめる(string age, AgeGrouping grouping, string expected)
    {
        Assert.Equal(expected, Anonymizer.GroupAge(age, grouping));
    }

    [Fact]
    public void 同じ属性の人がk人未満の行は除く()
    {
        // 年齢を10歳刻みにすると「女性・60-69」が3人、「男性・40-49」が1人
        var rows = new[]
        {
            Row("p1", "女性", "1960-04-01", 66),
            Row("p2", "女性", "1958-01-01", 68),
            Row("p3", "女性", "1962-09-09", 63),
            Row("p4", "男性", "1980-02-02", 46),
        };
        var options = new ExportAnonymization(AgeGrouping: AgeGrouping.TenYears, MinGroupSize: 2);

        var result = Anonymizer.Apply(rows, ["gender", "age"], options, null);

        Assert.Equal(1, result.RemovedCount);
        Assert.Equal(3, result.Rows.Count);
        Assert.All(result.Rows, r => Assert.Equal("60-69", r["age"]));
    }

    [Fact]
    public void 少人数の判定は出力する列の組み合わせで数える()
    {
        // 生年月日（日まで）を出すと全員がばらばらなので、k=2 なら全員除かれる
        var rows = new[]
        {
            Row("p1", "女性", "1960-04-01", 66),
            Row("p2", "女性", "1958-01-01", 68),
        };

        var withBirthDate = Anonymizer.Apply(rows, ["gender", "birthDate"], new ExportAnonymization(MinGroupSize: 2), null);
        var withoutBirthDate = Anonymizer.Apply(rows, ["gender"], new ExportAnonymization(MinGroupSize: 2), null);

        Assert.Equal(2, withBirthDate.RemovedCount);
        Assert.Equal(0, withoutBirthDate.RemovedCount);
    }

    [Fact]
    public void 連番は並べ替えてから振る()
    {
        // 元の順番が分かるよう、病名数の列に 1〜20 の番号を入れておく
        var rows = Enumerable.Range(1, 20).Select(i =>
        {
            var row = Row($"p{i:D2}", "女性", "1960-04-01", 66);
            row["conditionCount"] = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return row;
        }).ToArray();
        var options = new ExportAnonymization(IdMode: IdMode.Sequential);

        var result = Anonymizer.Apply(rows, AllColumns, options, null, new Random(42));

        Assert.Equal("P000001", result.Rows[0]["id"]);
        Assert.Equal("P000020", result.Rows[^1]["id"]);
        Assert.Equal(20, result.Rows.Select(r => r["id"]).Distinct().Count());

        // 元の順番（年齢順など）のまま番号を振ると、番号から元の並びが推測できてしまう
        var order = result.Rows.Select(r => int.Parse(r["conditionCount"]!, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        Assert.NotEqual(Enumerable.Range(1, 20), order);
        Assert.Equal(Enumerable.Range(1, 20), order.Order());  // 誰も消えていない
    }

    [Fact]
    public void 仮IDは同じ提供先なら同じ_ちがう提供先ならちがう()
    {
        var rows = new[] { Row("11111111-2222-3333-4444-555555555555", "女性", "1960-04-01", 66) };

        string IdFor(string recipient) =>
            Anonymizer.Apply(rows, AllColumns, new ExportAnonymization(IdMode: IdMode.Pseudonym, Recipient: recipient), Secret)
                .Rows[0]["id"]!;

        var a1 = IdFor("〇〇大学 研究室A");
        var a2 = IdFor("〇〇大学 研究室A");
        var b = IdFor("△△製薬");

        Assert.Equal(a1, a2);
        Assert.NotEqual(a1, b);
        Assert.Equal(20, a1.Length);
        Assert.DoesNotContain("11111111", a1);
    }

    [Fact]
    public void 提供先の名前の表記ゆれは同じ提供先として扱う()
    {
        // 全角・半角、前後の空白、大文字・小文字
        Assert.Equal(Anonymizer.NormalizeRecipient("ＡＢＣ研究所 "), Anonymizer.NormalizeRecipient("abc研究所"));
    }

    [Fact]
    public void 鍵がちがえば仮IDもちがう()
    {
        var key1 = Anonymizer.DeriveRecipientKey(Secret, "A");
        var key2 = Anonymizer.DeriveRecipientKey(Secret + "x", "A");

        Assert.NotEqual(Anonymizer.Pseudonym(key1, "p1"), Anonymizer.Pseudonym(key2, "p1"));
    }

    [Fact]
    public void 仮IDの順に並べる()
    {
        var rows = Enumerable.Range(1, 10).Select(i => Row($"p{i}", "女性", "1960-04-01", 66)).ToArray();
        var options = new ExportAnonymization(IdMode: IdMode.Pseudonym, Recipient: "A");

        var ids = Anonymizer.Apply(rows, AllColumns, options, Secret).Rows.Select(r => r["id"]!).ToArray();

        Assert.Equal(ids.Order(StringComparer.Ordinal), ids);
    }

    [Fact]
    public void 元のデータは書き換えない()
    {
        var row = Row("p1", "女性", "1960-04-01", 66);
        var options = new ExportAnonymization(IdMode: IdMode.Sequential, DatePrecision: DatePrecision.Year);

        Anonymizer.Apply([row], AllColumns, options, null);

        Assert.Equal("p1", row["id"]);
        Assert.Equal("1960-04-01", row["birthDate"]);
    }
}
