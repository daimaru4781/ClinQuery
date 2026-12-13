using ClinQuery.Api.Data;
using ClinQuery.Api.Models;

namespace ClinQuery.Api.Tests;

public class CriteriaSqlBuilderTests
{
    private const string Age = CriteriaSqlBuilder.AgeExpression;

    [Fact]
    public void 条件なしなら全員が対象()
    {
        var sql = CriteriaSqlBuilder.Build(null);

        Assert.Equal("TRUE", sql.Where);
        Assert.Empty(sql.Parameters);
    }

    [Fact]
    public void 性別と年齢をANDでつなぐ()
    {
        var criteria = new GroupCriterion
        {
            Operator = LogicalOperator.And,
            Children =
            [
                new GenderCriterion { Value = "F" },
                new AgeCriterion { Min = 40, Max = 75 },
            ],
        };

        var sql = CriteriaSqlBuilder.Build(criteria);

        Assert.Equal($"(p.gender = @c0 AND ({Age} >= @c1 AND {Age} <= @c2))", sql.Where);
        Assert.Equal("F", sql.Parameters["c0"]);
        Assert.Equal(40, sql.Parameters["c1"]);
        Assert.Equal(75, sql.Parameters["c2"]);
    }

    [Fact]
    public void 検査値は比較演算子と期間で絞り込む()
    {
        var criteria = new ObservationCriterion
        {
            Code = "4548-4",
            Comparator = Comparator.Gte,
            Value = 7.0m,
            Period = new Period(new DateOnly(2020, 1, 1), new DateOnly(2024, 12, 31)),
        };

        var sql = CriteriaSqlBuilder.Build(criteria);

        Assert.Equal(
            "EXISTS (SELECT 1 FROM observations o WHERE o.patient_id = p.id AND o.code = @c0"
            + " AND o.value_num >= @c1"
            + " AND o.observed_at >= CAST(@c2 AS date)"
            + " AND o.observed_at < CAST(@c3 AS date) + 1)",
            sql.Where);
        Assert.Equal("4548-4", sql.Parameters["c0"]);
        Assert.Equal(7.0m, sql.Parameters["c1"]);
        Assert.Equal("2020-01-01", sql.Parameters["c2"]);
        Assert.Equal("2024-12-31", sql.Parameters["c3"]);
    }

    [Theory]
    [InlineData(Comparator.Gt, ">")]
    [InlineData(Comparator.Gte, ">=")]
    [InlineData(Comparator.Lt, "<")]
    [InlineData(Comparator.Lte, "<=")]
    [InlineData(Comparator.Eq, "=")]
    public void 比較演算子は決まった記号に変換する(Comparator comparator, string expected)
    {
        var criteria = new ObservationCriterion { Code = "4548-4", Comparator = comparator, Value = 7m };

        var sql = CriteriaSqlBuilder.Build(criteria);

        Assert.Contains($"o.value_num {expected} @c1", sql.Where);
    }

    [Fact]
    public void 除外条件はNOTで囲む()
    {
        var criteria = new MedicationCriterion { Code = "860975", Negate = true };

        var sql = CriteriaSqlBuilder.Build(criteria);

        Assert.Equal(
            "NOT (EXISTS (SELECT 1 FROM medications m WHERE m.patient_id = p.id AND m.code = @c0))",
            sql.Where);
    }

    [Fact]
    public void 入れ子のORグループは括弧でまとめる()
    {
        var criteria = new GroupCriterion
        {
            Operator = LogicalOperator.And,
            Children =
            [
                new ConditionCriterion { Code = "44054006" },
                new GroupCriterion
                {
                    Operator = LogicalOperator.Or,
                    Children =
                    [
                        new GenderCriterion { Value = "F" },
                        new AgeCriterion { Min = 70 },
                    ],
                },
            ],
        };

        var sql = CriteriaSqlBuilder.Build(criteria);

        Assert.Equal(
            "(EXISTS (SELECT 1 FROM conditions c WHERE c.patient_id = p.id AND c.code = @c0)"
            + $" AND (p.gender = @c1 OR ({Age} >= @c2)))",
            sql.Where);
        Assert.Equal(3, sql.Parameters.Count);
    }

    [Theory]
    [InlineData(LogicalOperator.And, "TRUE")]
    [InlineData(LogicalOperator.Or, "FALSE")]
    public void 空のグループ(LogicalOperator op, string expected)
    {
        var sql = CriteriaSqlBuilder.Build(new GroupCriterion { Operator = op });

        Assert.Equal(expected, sql.Where);
    }

    [Fact]
    public void 入力した値はSQLに入らずパラメータになる()
    {
        const string attack = "x'; DROP TABLE patients; --";
        var criteria = new ConditionCriterion { Code = attack };

        var sql = CriteriaSqlBuilder.Build(criteria);

        Assert.DoesNotContain("DROP", sql.Where);
        Assert.Equal(attack, sql.Parameters["c0"]);
    }
}
