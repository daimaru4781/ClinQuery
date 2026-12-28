using ClinQuery.Api.Models;
using ClinQuery.Api.Templates;   // namespace を Templates に直したら、ここも直す

namespace ClinQuery.Api.Tests;

public class TemplateRulesTests
{
    // テストで使う、空でない条件
    private static readonly Criterion SomeCriteria = new GenderCriterion { Value = "F" };

    // ---- 入力チェック ----

    [Fact]
    public void 正しい入力ならエラーなし()
    {
        var request = new SaveTemplateRequest("糖尿病の依頼", "説明", false, SomeCriteria);

        Assert.Empty(TemplateRules.ValidateParameter(request));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]                // 空白だけ
    public void 名前が空ならエラー(string? name)
    {
        var errors = TemplateRules.ValidateParameter(new SaveTemplateRequest(name, "", false, SomeCriteria));

        Assert.Equal(["テンプレート名は1〜50文字で入力してください。"], errors["name"]);
    }

    [Fact]
    public void 名前は五十文字ちょうどまで_前後の空白は数えない()
    {
        Assert.Empty(TemplateRules.ValidateParameter(new SaveTemplateRequest(" " + new string('あ', 50) + " ", "", false, SomeCriteria)));
        Assert.True(TemplateRules.ValidateParameter(new SaveTemplateRequest(new string('あ', 51), "", false, SomeCriteria)).ContainsKey("name"));
    }

    [Fact]
    public void 説明は二百文字ちょうどまで()
    {
        Assert.Empty(TemplateRules.ValidateParameter(new SaveTemplateRequest("名前", new string('あ', 200), false, SomeCriteria)));
        Assert.True(TemplateRules.ValidateParameter(new SaveTemplateRequest("名前", new string('あ', 201), false, SomeCriteria)).ContainsKey("description"));
    }

    [Fact]
    public void 説明がnullでもエラーにならない()
    {
        Assert.Empty(TemplateRules.ValidateParameter(new SaveTemplateRequest("名前", null, false, SomeCriteria)));
    }

    [Fact]
    public void 条件なしと空のグループは保存できない()
    {
        Assert.True(TemplateRules.ValidateParameter(new SaveTemplateRequest("名前", "", false, null)).ContainsKey("criteria"));
        Assert.True(TemplateRules.ValidateParameter(new SaveTemplateRequest("名前", "", false, new GroupCriterion())).ContainsKey("criteria"));
    }

    // ---- 名前のそろえ方 ----

    [Theory]
    [InlineData("  Template ", "template")]       // 前後の空白・大文字
    [InlineData("ＡＢＣ", "abc")]                // 全角英字
    [InlineData("ﾃﾝﾌﾟﾚｰﾄ", "テンプレート")]       // 半角カナ
    [InlineData(null, "")]
    public void 名前は表記ゆれをそろえる(string? input, string expected)
    {
        Assert.Equal(expected, TemplateRules.NormalizeName(input));
    }

    // ---- コードの取り出し ----

    [Fact]
    public void コードを種類ごとに取り出す_入れ子と除外の中も()
    {
        var criteria = new GroupCriterion
        {
            Children =
            [
                new ConditionCriterion { Code = "44054006" },
                new GenderCriterion { Value = "F" },                      // コードを持たない条件は無視
                new GroupCriterion
                {
                    Operator = LogicalOperator.Or,
                    Negate = true,                                        // 除外のグループの中も取り出す
                    Children =
                    [
                        new ObservationCriterion { Code = "4548-4", Comparator = Comparator.Gte, Value = 7.0m },
                        new MedicationCriterion { Code = "860975" },
                        new ConditionCriterion { Code = "44054006" },     // 重複は1つにまとめる
                    ],
                },
            ],
        };

        var refs = TemplateRules.CollectCodes(criteria);

        Assert.Equal(["44054006"], refs.Conditions);
        Assert.Equal(["4548-4"], refs.Observations);
        Assert.Equal(["860975"], refs.Medications);
    }

    [Fact]
    public void 条件がnullなら何も取り出さない()
    {
        var refs = TemplateRules.CollectCodes(null);

        Assert.Empty(refs.Conditions);
        Assert.Empty(refs.Observations);
        Assert.Empty(refs.Medications);
    }

    // ---- code_labels ----

    [Fact]
    public void 表示名の対応表は種類とコードをキーにする()
    {
        var labels = TemplateRules.BuildCodeLabels(
            [new CodeSummary { Code = "44054006", Description = "Diabetes" }],
            [new CodeSummary { Code = "4548-4", Description = "HbA1c" }],
            []);

        Assert.Equal(
            new Dictionary<string, string>
            {
                ["condition:44054006"] = "Diabetes",
                ["observation:4548-4"] = "HbA1c",
            },
            labels);
    }
}