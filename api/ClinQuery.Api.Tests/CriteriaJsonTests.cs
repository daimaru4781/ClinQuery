using System.Text.Json;
using ClinQuery.Api.Models;

namespace ClinQuery.Api.Tests;

/// <summary>画面（web/src/criteria.ts）が送る JSON を、API が正しく読めることを確かめる。</summary>
public class CriteriaJsonTests
{
  private static readonly JsonSerializerOptions Options = JsonConfig.CreateWebOptions();

  [Fact]
  public void 画面から届く形のJSONを読める()
  {
    const string json = """
            {
              "criteria": {
                "type": "group",
                "operator": "and",
                "negate": false,
                "children": [
                  { "type": "condition", "code": "44054006", "negate": false },
                  { "type": "observation", "code": "4548-4", "comparator": "gte", "value": 7.0,
                    "period": { "from": "2020-01-01", "to": "2024-12-31" }, "negate": false },
                  { "type": "medication", "code": "860975", "negate": true },
                  { "type": "group", "operator": "or", "negate": false, "children": [
                    { "type": "gender", "value": "F", "negate": false },
                    { "type": "age", "min": 70, "negate": false }
                  ] }
                ]
              },
              "page": 2,
              "pageSize": 50,
              "sortBy": "age",
              "sortDir": "desc"
            }
            """;

    var request = JsonSerializer.Deserialize<PatientSearchRequest>(json, Options)!;

    var root = Assert.IsType<GroupCriterion>(request.Criteria);
    Assert.Equal(LogicalOperator.And, root.Operator);
    Assert.Equal(4, root.Children.Count);

    var observation = Assert.IsType<ObservationCriterion>(root.Children[1]);
    Assert.Equal(Comparator.Gte, observation.Comparator);
    Assert.Equal(7.0m, observation.Value);
    Assert.Equal(new DateOnly(2024, 12, 31), observation.Period?.To);

    Assert.True(Assert.IsType<MedicationCriterion>(root.Children[2]).Negate);

    var orGroup = Assert.IsType<GroupCriterion>(root.Children[3]);
    Assert.Equal(LogicalOperator.Or, orGroup.Operator);
    Assert.IsType<AgeCriterion>(orGroup.Children[1]);

    Assert.Equal(2, request.Page);
    Assert.Equal(50, request.PageSize);
  }

  [Fact]
  public void typeが先頭になくても読める()
  {
    const string json = """{ "code": "44054006", "type": "condition" }""";

    var criterion = JsonSerializer.Deserialize<Criterion>(json, Options);

    Assert.IsType<ConditionCriterion>(criterion);
  }

  [Fact]
  public void typeがなければ種類不明の条件になる()
  {
    const string json = """{ "code": "44054006" }""";

    var criterion = JsonSerializer.Deserialize<Criterion>(json, Options);

    Assert.Equal(typeof(Criterion), criterion!.GetType());
  }

  [Fact]
  public void ページ指定を省略すると既定値になる()
  {
    var request = JsonSerializer.Deserialize<PatientSearchRequest>("""{ "criteria": null }""", Options)!;

    Assert.Null(request.Criteria);
    Assert.Equal(1, request.Page);
    Assert.Equal(20, request.PageSize);
  }

  [Fact]
  public void 保存した条件JSONを読み戻すと同じ条件になる()
  {
    var options = JsonConfig.CreateWebOptions();
    Criterion original = new GroupCriterion
    {
      Children = [new ConditionCriterion { Code = "44054006" }, new GroupCriterion { Negate = true, Children = [new MedicationCriterion { Code = "860975" }] }],
    };

    var json = JsonSerializer.Serialize(original, options);   // 保存するときと同じ書き方
    var restored = JsonSerializer.Deserialize<Criterion>(json, options);

    Assert.StartsWith("{\"type\":\"group\"", json);
    Assert.Equal(json, JsonSerializer.Serialize(restored, options));   // もう一度書き出して比べる
  }
}
