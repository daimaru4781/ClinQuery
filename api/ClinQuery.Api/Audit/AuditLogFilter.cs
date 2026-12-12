namespace ClinQuery.Api.Audit;

/// <summary>GET /api/audit-logs の絞り込み条件。クエリ文字列から受け取る。</summary>
public sealed record AuditLogFilter(
    DateOnly? From,
    DateOnly? To,
    string? UserName,
    string? Action,
    bool FailedOnly = false,
    int Page = 1,
    int PageSize = 50)
{
    public const int MaxPageSize = 200;

    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (From is { } from && To is { } to && from > to)
            errors["from"] = ["期間の開始日が終了日より後になっています。"];
        if (Action is { Length: > 0 } action && !AuditActions.All.Contains(action))
            errors["action"] = ["操作の種類が正しくありません。"];
        if (UserName is { Length: > 64 })
            errors["userName"] = ["ユーザー名が長すぎます。"];
        if (Page < 1)
            errors["page"] = ["page は 1 以上を指定してください。"];
        if (PageSize is < 1 or > MaxPageSize)
            errors["pageSize"] = [$"pageSize は 1〜{MaxPageSize} の範囲で指定してください。"];
        return errors;
    }
}
