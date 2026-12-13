using ClinQuery.Api.Data;
using ClinQuery.Api.Models;

namespace ClinQuery.Api.Tests;

public class CriteriaValidatorTests
{
    private static GroupCriterion And(params Criterion[] children) =>
        new() { Operator = LogicalOperator.And, Children = children };

    [Fact]
    public void 正しい条件ならエラーなし()
    {
        var criteria = And(
            new GenderCriterion { Value = "F" },
            new AgeCriterion { Min = 40 },
            new ConditionCriterion { Code = "44054006" },
            new ObservationCriterion { Code = "4548-4", Comparator = Comparator.Gte, Value = 7m },
            new MedicationCriterion { Code = "860975", Negate = true });

        Assert.Empty(CriteriaValidator.Validate(criteria));
    }

    [Fact]
    public void 条件なしと空のいちばん外側のグループは許す()
    {
        Assert.Empty(CriteriaValidator.Validate(null));
        Assert.Empty(CriteriaValidator.Validate(And()));
    }

    [Fact]
    public void コードが空ならエラーの場所を返す()
    {
        var errors = CriteriaValidator.Validate(And(new ConditionCriterion { Code = " " }));

        Assert.Contains("criteria.children[0].code", errors.Keys);
    }

    [Fact]
    public void 検査値は比較方法と値が必須()
    {
        var errors = CriteriaValidator.Validate(And(new ObservationCriterion { Code = "4548-4" }));

        Assert.Contains("criteria.children[0].comparator", errors.Keys);
        Assert.Contains("criteria.children[0].value", errors.Keys);
    }

    [Fact]
    public void 年齢の下限が上限より大きいとエラー()
    {
        var errors = CriteriaValidator.Validate(And(new AgeCriterion { Min = 80, Max = 20 }));

        Assert.Contains("criteria.children[0].min", errors.Keys);
    }

    [Fact]
    public void 期間の開始が終了より後だとエラー()
    {
        var criteria = And(new MedicationCriterion
        {
            Code = "860975",
            Period = new Period(new DateOnly(2024, 1, 1), new DateOnly(2023, 1, 1)),
        });

        var errors = CriteriaValidator.Validate(criteria);

        Assert.Contains("criteria.children[0].period", errors.Keys);
    }

    [Fact]
    public void 入れ子の空グループはエラー()
    {
        var errors = CriteriaValidator.Validate(And(And()));

        Assert.Contains("criteria.children[0]", errors.Keys);
    }

    [Fact]
    public void 入れ子が深すぎるとエラー()
    {
        Criterion criteria = new GenderCriterion { Value = "F" };
        for (var i = 0; i < CriteriaValidator.MaxDepth + 1; i++)
        {
            criteria = And(criteria);
        }

        var errors = CriteriaValidator.Validate(criteria);

        Assert.NotEmpty(errors);
    }

    [Fact]
    public void 条件が多すぎるとエラー()
    {
        var children = Enumerable.Range(0, CriteriaValidator.MaxNodes)
            .Select(_ => (Criterion)new GenderCriterion { Value = "F" })
            .ToArray();

        var errors = CriteriaValidator.Validate(And(children));

        Assert.Contains("criteria", errors.Keys);
    }

    [Fact]
    public void 種類が分からない条件はエラー()
    {
        var errors = CriteriaValidator.Validate(And(new Criterion()));

        Assert.Contains("criteria.children[0].type", errors.Keys);
    }
}
