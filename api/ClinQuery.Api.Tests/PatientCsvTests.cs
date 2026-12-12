using ClinQuery.Api.Data;
using ClinQuery.Api.Models;

namespace ClinQuery.Api.Tests;

public class PatientCsvTests
{
    private static readonly PatientListItem Patient = new()
    {
        Id = Guid.Parse("11111111-2222-3333-4444-555555555555"),
        Gender = "F",
        BirthDate = "1960-04-01",
        DeathDate = null,
        Age = 66,
        ConditionCount = 3,
        LastEncounterAt = new DateTime(2024, 7, 30, 19, 0, 0, DateTimeKind.Utc),
    };

    [Fact]
    public void 選んだ列だけを決まった順番で出力する()
    {
        // 指定の順番に関係なく、Columns に書いた順で出る
        var csv = PatientCsv.Build([Patient], ["age", "id", "gender"]);

        Assert.Equal(
            "患者ID,性別,年齢\r\n"
            + "11111111-2222-3333-4444-555555555555,女性,66\r\n",
            csv);
    }

    [Fact]
    public void 空の値は空欄にする()
    {
        // 列の順番は Columns の順（最終受診日 → 死亡日）。死亡日がない人は空欄になる
        var csv = PatientCsv.Build([Patient], ["birthDate", "deathDate", "lastEncounterAt"]);

        Assert.Equal("生年月日,最終受診日,死亡日\r\n1960-04-01,2024-07-30,\r\n", csv);
    }

    [Fact]
    public void 患者がいなくても見出しは出す()
    {
        Assert.Equal("患者ID\r\n", PatientCsv.Build([], ["id"]));
    }

    [Theory]
    [InlineData("abc", "abc")]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
    [InlineData("1行目\n2行目", "\"1行目\n2行目\"")]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("=HYPERLINK(\"x\",\"y\")", "\"'=HYPERLINK(\"\"x\"\",\"\"y\"\")\"")]
    [InlineData(null, "")]
    public void 値のエスケープ(string? value, string expected)
    {
        Assert.Equal(expected, PatientCsv.Escape(value));
    }

    [Fact]
    public void 知らない列は出力できない()
    {
        Assert.True(PatientCsv.IsKnownColumn("age"));
        Assert.False(PatientCsv.IsKnownColumn("name"));
    }
}
