using System.Text.Json.Serialization;

namespace ClinQuery.Api.Models;

// 抽出条件を木構造で表す。画面からは次のような JSON で届く。
//
// {
//   "type": "group", "operator": "and",
//   "children": [
//     { "type": "condition",   "code": "44054006" },
//     { "type": "observation", "code": "4548-4", "comparator": "gte", "value": 7.0,
//       "period": { "from": "2020-01-01", "to": "2024-12-31" } },
//     { "type": "medication",  "code": "860975", "negate": true }
//   ]
// }
//
// "type" で種類を見分ける。"negate": true は「その条件に当てはまらない」を表す（除外条件）。

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(GroupCriterion), "group")]
[JsonDerivedType(typeof(GenderCriterion), "gender")]
[JsonDerivedType(typeof(AgeCriterion), "age")]
[JsonDerivedType(typeof(ConditionCriterion), "condition")]
[JsonDerivedType(typeof(ObservationCriterion), "observation")]
[JsonDerivedType(typeof(MedicationCriterion), "medication")]
public record Criterion
{
    // 抽象クラスにしないのは、"type" が無い JSON を 500 エラーではなく入力エラーとして返すため
    public bool Negate { get; init; }
}

public enum LogicalOperator
{
    And,
    Or,
}

public enum Comparator
{
    Gt,
    Gte,
    Lt,
    Lte,
    Eq,
}

/// <summary>期間（両端を含む）。どちらか片方だけでもよい。</summary>
public sealed record Period(DateOnly? From, DateOnly? To);

/// <summary>子の条件を AND / OR でまとめる。</summary>
public sealed record GroupCriterion : Criterion
{
    public LogicalOperator Operator { get; init; } = LogicalOperator.And;
    public IReadOnlyList<Criterion> Children { get; init; } = [];
}

/// <summary>性別（"M" / "F"）。</summary>
public sealed record GenderCriterion : Criterion
{
    public string? Value { get; init; }
}

/// <summary>年齢の範囲（死亡者は死亡時点の年齢）。</summary>
public sealed record AgeCriterion : Criterion
{
    public int? Min { get; init; }
    public int? Max { get; init; }
}

/// <summary>病名（SNOMED CT）。期間は発症日で絞り込む。</summary>
public sealed record ConditionCriterion : Criterion
{
    public string? Code { get; init; }
    public Period? Period { get; init; }
}

/// <summary>検査値（LOINC）。期間内に一度でも条件を満たす結果があれば該当する。</summary>
public sealed record ObservationCriterion : Criterion
{
    public string? Code { get; init; }
    public Comparator? Comparator { get; init; }
    public decimal? Value { get; init; }
    public Period? Period { get; init; }
}

/// <summary>処方薬（RxNorm）。期間は処方開始日で絞り込む。</summary>
public sealed record MedicationCriterion : Criterion
{
    public string? Code { get; init; }
    public Period? Period { get; init; }
}

/// <summary>POST /api/patients/search の本文。</summary>
public sealed record PatientSearchRequest(
    Criterion? Criteria,
    int Page = 1,
    int PageSize = 20,
    string? SortBy = null,
    string? SortDir = null);
