namespace ClinQuery.Api.Models;

/// <summary>患者一覧の検索条件（段階2では条件の種類を固定）。クエリ文字列から受け取る。</summary>
public sealed record PatientSearchQuery(
    string? Gender,
    int? MinAge,
    int? MaxAge,
    string? ConditionCode,
    int Page = 1,
    int PageSize = 20,
    string? SortBy = null,
    string? SortDir = null);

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

public sealed class ConditionSummary
{
    public string Code { get; set; } = "";
    public string Description { get; set; } = "";
    public long PatientCount { get; set; }
}
