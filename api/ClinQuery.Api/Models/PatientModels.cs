namespace ClinQuery.Api.Models;

/// <summary>
/// GET /api/patients の検索条件（段階2の固定条件）。クエリ文字列から受け取る。
/// 内部では抽出条件の木（Criterion）に変換して、POST /api/patients/search と同じ処理で検索する。
/// </summary>
public sealed record PatientSearchQuery(
    string? Gender,
    int? MinAge,
    int? MaxAge,
    string? ConditionCode,
    int Page = 1,
    int PageSize = 20,
    string? SortBy = null,
    string? SortDir = null)
{
    public PatientSearchRequest ToRequest()
    {
        var children = new List<Criterion>();
        if (Gender is not null) children.Add(new GenderCriterion { Value = Gender });
        if (MinAge is not null || MaxAge is not null) children.Add(new AgeCriterion { Min = MinAge, Max = MaxAge });
        if (!string.IsNullOrWhiteSpace(ConditionCode)) children.Add(new ConditionCriterion { Code = ConditionCode });

        var criteria = new GroupCriterion { Operator = LogicalOperator.And, Children = children };
        return new PatientSearchRequest(criteria, Page, PageSize, SortBy, SortDir);
    }
}

public sealed class PatientListItem
{
    public Guid Id { get; set; }
    public string Gender { get; set; } = "";
    public string BirthDate { get; set; } = "";
    public string? DeathDate { get; set; }
    public int Age { get; set; }
    public long ConditionCount { get; set; }
    public DateTime? LastEncounterAt { get; set; }
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, long Total, int Page, int PageSize);

/// <summary>病名・検査項目・処方薬のプルダウン用。</summary>
public sealed class CodeSummary
{
    public string Code { get; set; } = "";
    public string Description { get; set; } = "";
    public string? Units { get; set; }
    public long PatientCount { get; set; }
}
