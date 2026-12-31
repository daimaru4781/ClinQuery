using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Dapper;
using Npgsql;

namespace ClinQuery.Api.Audit;

/// <summary>監査ログに記録する操作の種類。画面の表示名は web/src/audit.ts にある。</summary>
public static class AuditActions
{
    public const string Login = "auth.login";                    // 失敗も記録する（Succeeded = false）
    public const string Logout = "auth.logout";
    public const string PasswordChange = "auth.password_change";
    public const string PatientSearch = "patients.search";
    public const string PatientExport = "patients.export";
    public const string StatsView = "stats.view";
    public const string ObservationStatsView = "stats.observation";
    public const string UserCreate = "users.create";
    public const string UserUpdate = "users.update";
    public const string UserPasswordReset = "users.password_reset";
    public const string AuditView = "audit.view";
    public const string TemplateCreate = "templates.create";
    public const string TemplateUpdate = "templates.update";
    public const string TemplateDelete = "templates.delete";

    public static readonly IReadOnlyList<string> All =
    [
        Login, Logout, PasswordChange, PatientSearch, PatientExport, StatsView, ObservationStatsView,
        UserCreate, UserUpdate, UserPasswordReset, AuditView, TemplateCreate, TemplateUpdate, TemplateDelete
    ];
}

/// <summary>操作した人。ログイン前（ログイン失敗など）やコマンドからの操作では、画面のログイン情報が使えないので明示する。</summary>
public sealed record AuditActor(long? UserId, string UserName);

/// <summary>一覧に返す1件。</summary>
public sealed record AuditLogEntry(
    long Id,
    DateTime OccurredAt,
    long? UserId,
    string UserName,
    string Action,
    bool Succeeded,
    long? ResultCount,
    string? IpAddress,
    JsonElement? Detail);

/// <summary>
/// 監査ログ。誰が・いつ・何をしたか（どんな条件で何人分のデータに触れたか）を記録する。
///
/// - 記録に失敗したら、その操作も失敗させる（記録のないデータ提供をしない）。
/// - アプリは追記だけを行い、DB のトリガーで変更・削除を禁止している。
///   ただしこれはアプリの不具合や操作ミスへの備えで、DB の管理者権限があれば外せる。
///   本番では、DB の権限を分ける・ログを別の場所にも送る、などを組み合わせる。
/// </summary>
public sealed class AuditLog(NpgsqlDataSource dataSource, IHttpContextAccessor httpContextAccessor)
{
    /// <summary>コマンドから実行したときに、操作した人として記録する名前。</summary>
    public const string CommandLineActor = "(サーバーのコマンド)";

    // 抽出条件は画面から届いたときと同じ形（"type" 付き）で保存する
    private static readonly JsonSerializerOptions JsonOptions = JsonConfig.CreateWebOptions();

    public static string? SerializeDetail(object? detail) =>
        detail is null ? null : JsonSerializer.Serialize(detail, detail.GetType(), JsonOptions);

    /// <summary>
    /// 1件記録する。actor を省略すると、今のリクエストのログイン中の人を記録する。
    /// 途中でブラウザが閉じられても記録は残したいので、キャンセルは受け付けない。
    /// </summary>
    public async Task WriteAsync(
        string action,
        object? detail = null,
        long? resultCount = null,
        bool succeeded = true,
        AuditActor? actor = null)
    {
        var http = httpContextAccessor.HttpContext;
        actor ??= CurrentActor(http?.User);

        await using var connection = await dataSource.OpenConnectionAsync();
        await connection.ExecuteAsync("""
            INSERT INTO audit_logs (user_id, user_name, action, succeeded, result_count, ip_address, detail)
            VALUES (@UserId, @UserName, @Action, @Succeeded, @ResultCount, @IpAddress, CAST(@Detail AS jsonb))
            """,
            new
            {
                actor.UserId,
                actor.UserName,
                Action = action,
                Succeeded = succeeded,
                ResultCount = resultCount,
                IpAddress = FormatIp(http?.Connection.RemoteIpAddress),
                Detail = SerializeDetail(detail),
            });
    }

    public async Task<(IReadOnlyList<AuditLogEntry> Items, long Total)> QueryAsync(
        AuditLogFilter filter, string timeZone, CancellationToken ct)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();
        parameters.Add("TimeZone", timeZone);

        // 日付は利用者の地域の暦日で区切る（UTC の日付で区切ると、日本では朝9時で日が変わってしまう）
        if (filter.From is { } from)
        {
            conditions.Add("occurred_at >= (CAST(@From AS date)::timestamp AT TIME ZONE @TimeZone)");
            parameters.Add("From", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
        if (filter.To is { } to)
        {
            conditions.Add("occurred_at < ((CAST(@To AS date) + 1)::timestamp AT TIME ZONE @TimeZone)");
            parameters.Add("To", to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
        if (!string.IsNullOrWhiteSpace(filter.UserName))
        {
            conditions.Add("user_name = @UserName");
            parameters.Add("UserName", filter.UserName.Trim().ToLowerInvariant());
        }
        if (!string.IsNullOrWhiteSpace(filter.Action))
        {
            conditions.Add("action = @Action");
            parameters.Add("Action", filter.Action);
        }
        if (filter.FailedOnly)
        {
            conditions.Add("NOT succeeded");
        }

        var where = conditions.Count == 0 ? "" : "WHERE " + string.Join(" AND ", conditions);
        parameters.Add("Limit", filter.PageSize);
        parameters.Add("Offset", (filter.Page - 1) * filter.PageSize);

        var sql = $"""
            SELECT count(*) FROM audit_logs {where};

            SELECT id, occurred_at, user_id, user_name, action, succeeded, result_count, ip_address, detail::text AS detail
            FROM audit_logs
            {where}
            ORDER BY occurred_at DESC, id DESC
            LIMIT @Limit OFFSET @Offset;
            """;

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        using var results = await connection.QueryMultipleAsync(new CommandDefinition(sql, parameters, cancellationToken: ct));
        var total = await results.ReadSingleAsync<long>();
        var rows = await results.ReadAsync<AuditLogRow>();

        var items = rows.Select(r => new AuditLogEntry(
                r.Id,
                DateTime.SpecifyKind(r.OccurredAt, DateTimeKind.Utc),
                r.UserId,
                r.UserName,
                r.Action,
                r.Succeeded,
                r.ResultCount,
                r.IpAddress,
                r.Detail is null ? null : JsonDocument.Parse(r.Detail).RootElement.Clone()))
            .ToArray();
        return (items, total);
    }

    private static AuditActor CurrentActor(ClaimsPrincipal? user)
    {
        var idText = user?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        long? id = long.TryParse(idText, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;
        return new AuditActor(id, user?.FindFirst(ClaimTypes.Name)?.Value ?? "(不明)");
    }

    private static string? FormatIp(IPAddress? address) =>
        address is null ? null : (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString();

    // DB から読むときの形（detail は文字列で受け取り、JSON に変換する）
    private sealed class AuditLogRow
    {
        public long Id { get; set; }
        public DateTime OccurredAt { get; set; }
        public long? UserId { get; set; }
        public string UserName { get; set; } = "";
        public string Action { get; set; } = "";
        public bool Succeeded { get; set; }
        public long? ResultCount { get; set; }
        public string? IpAddress { get; set; }
        public string? Detail { get; set; }
    }
}
