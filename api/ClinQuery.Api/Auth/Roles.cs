namespace ClinQuery.Api.Auth;

/// <summary>
/// 役割（ロール）。できることは下の表のとおりで、上の役割は下の役割のことがすべてできる。
///
/// | 役割      | 集計グラフ | 患者一覧・CSV 出力 | ユーザー管理・監査ログ |
/// |-----------|:---------:|:-----------------:|:--------------------:|
/// | viewer    | ○         |                   |                      |
/// | extractor | ○         | ○                 |                      |
/// | admin     | ○         | ○                 | ○                    |
///
/// 個人単位のデータ（患者一覧・CSV）に触れる人を絞るのが目的。
/// </summary>
public static class Roles
{
    public const string Viewer = "viewer";
    public const string Extractor = "extractor";
    public const string Admin = "admin";

    public static readonly IReadOnlyList<string> All = [Viewer, Extractor, Admin];

    public static bool IsValid(string? role) => role is not null && All.Contains(role);

    public static bool CanViewStats(string? role) => IsValid(role);

    public static bool CanViewPatients(string? role) => role is Extractor or Admin;

    public static bool CanManageUsers(string? role) => role is Admin;

    public static bool CanViewAuditLogs(string? role) => role is Admin;
}

/// <summary>認可ポリシーの名前。エンドポイントに .RequireAuthorization(Policies.XXX) で付ける。</summary>
public static class Policies
{
    public const string CanViewStats = nameof(CanViewStats);
    public const string CanViewPatients = nameof(CanViewPatients);
    public const string CanManageUsers = nameof(CanManageUsers);
    public const string CanViewAuditLogs = nameof(CanViewAuditLogs);

    /// <summary>ログインしていればよい（パスワード変更が必要な人も含む）。</summary>
    public const string SignedIn = nameof(SignedIn);
}

/// <summary>ログイン用 Cookie に入れる独自のクレーム。</summary>
public static class AppClaims
{
    public const string DisplayName = "clinquery:display_name";
    public const string SecurityStamp = "clinquery:security_stamp";
    public const string MustChangePassword = "clinquery:must_change_password";
}
