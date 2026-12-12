using System.Text.Json;
using ClinQuery.Api.Audit;
using ClinQuery.Api.Auth;
using ClinQuery.Api.Models;

namespace ClinQuery.Api.Tests;

public class AuditTests
{
    [Fact]
    public void 抽出条件は種類つきで記録する()
    {
        Criterion criteria = new GroupCriterion
        {
            Operator = LogicalOperator.And,
            Children = [new ConditionCriterion { Code = "44054006" }, new MedicationCriterion { Code = "860975", Negate = true }],
        };

        var json = AuditLog.SerializeDetail(new { criteria, columns = new[] { "id", "age" } })!;

        // あとで「どんな条件だったか」を正確に読み返せるよう、画面から届いたときと同じ形で残す
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement.GetProperty("criteria");
        Assert.Equal("group", root.GetProperty("type").GetString());
        Assert.Equal("and", root.GetProperty("operator").GetString());
        Assert.Equal("condition", root.GetProperty("children")[0].GetProperty("type").GetString());
        Assert.True(root.GetProperty("children")[1].GetProperty("negate").GetBoolean());
        Assert.Equal("age", doc.RootElement.GetProperty("columns")[1].GetString());
    }

    [Fact]
    public void 詳細がなければnull()
    {
        Assert.Null(AuditLog.SerializeDetail(null));
    }

    [Fact]
    public void 操作の種類に重複がない()
    {
        Assert.Equal(AuditActions.All.Count, AuditActions.All.Distinct().Count());
    }

    [Fact]
    public void 正しい絞り込み条件ならエラーなし()
    {
        var filter = new AuditLogFilter(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 12), "admin", AuditActions.PatientExport);

        Assert.Empty(filter.Validate());
    }

    [Fact]
    public void 期間が逆ならエラー()
    {
        var filter = new AuditLogFilter(new DateOnly(2026, 12, 12), new DateOnly(2026, 12, 1), null, null);

        Assert.Contains("from", filter.Validate().Keys);
    }

    [Fact]
    public void 知らない操作の種類はエラー()
    {
        var filter = new AuditLogFilter(null, null, null, "patients.delete");

        Assert.Contains("action", filter.Validate().Keys);
    }

    [Theory]
    [InlineData(0, 50)]
    [InlineData(1, 0)]
    [InlineData(1, AuditLogFilter.MaxPageSize + 1)]
    public void ページの指定が範囲外ならエラー(int page, int pageSize)
    {
        var filter = new AuditLogFilter(null, null, null, null, Page: page, PageSize: pageSize);

        Assert.NotEmpty(filter.Validate());
    }
}

public class AdminCommandsTests
{
    [Theory]
    [InlineData(new[] { "reset-password", "admin" }, true)]
    [InlineData(new[] { "reset-password" }, true)]          // 引数が足りなくても、コマンドとして扱って使い方を表示する
    [InlineData(new string[0], false)]
    [InlineData(new[] { "--urls", "http://+:8080" }, false)]
    public void 管理用コマンドかどうか(string[] args, bool expected)
    {
        Assert.Equal(expected, AdminCommands.IsCommand(args));
    }

    [Fact]
    public void 仮パスワードは16文字で毎回ちがう()
    {
        var a = AccountRules.GenerateTemporaryPassword();
        var b = AccountRules.GenerateTemporaryPassword();

        Assert.Equal(16, a.Length);
        Assert.NotEqual(a, b);

        // 仮パスワードはパスワードの決まりを満たし、読み間違えやすい文字を含まない
        Assert.Empty(AccountRules.ValidatePassword(a, "admin"));
        Assert.DoesNotContain(a, c => "0O1lI".Contains(c));
    }
}
