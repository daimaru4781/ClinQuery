using ClinQuery.Api.Audit;
using ClinQuery.Api.Auth;

namespace ClinQuery.Api.Endpoints;

/// <summary>段階6-2：監査ログの閲覧（管理者だけ）。</summary>
public static class AuditEndpoints
{
    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder app)
    {
        // 例: GET /api/audit-logs?from=2026-12-01&to=2026-12-12&userName=yamada&action=patients.export&failedOnly=true
        app.MapGet("/api/audit-logs", async (
            [AsParameters] AuditLogFilter filter,
            AuditLog audit,
            IConfiguration configuration,
            CancellationToken ct) =>
        {
            var errors = filter.Validate();
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var timeZone = configuration["App:TimeZone"] is { Length: > 0 } tz ? tz : "Asia/Tokyo";
            var (items, total) = await audit.QueryAsync(filter, timeZone, ct);

            // 監査ログを見たことも記録する（誰がいつ、どの範囲を確認したか）
            await audit.WriteAsync(AuditActions.AuditView, new { filter }, resultCount: total);

            return Results.Ok(new { items, total, filter.Page, filter.PageSize });
        }).RequireAuthorization(Policies.CanViewAuditLogs);

        return app;
    }
}
