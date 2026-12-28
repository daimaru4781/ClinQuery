namespace ClinQuery.Api.Models;

/// <summary>
/// POST /api/criteria-templates/ の本文。
/// </summary>
public sealed record SaveTemplateRequest(
    string? Name = null,
    string? Description = null,
    bool IsShared = false,
    Criterion? Criteria = null
);

/// <summary>
/// POST /api/criteria-templates/ のレスポンステンプレート
/// </summary>
public sealed record CriteriaTemplateResponse(
    long Id,
    string Name,
    string Description,
    bool IsShared,
    bool IsMine,
    bool CanEdit,
    bool CanDelete,
    string OwnerUserName,
    string OwnerDisplayName,
    Criterion Criteria,
    IReadOnlyDictionary<string, string> CodeLabels,
    int Version,
    DateTime UpdatedAt
);