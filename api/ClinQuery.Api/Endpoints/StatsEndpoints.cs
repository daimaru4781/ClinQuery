using ClinQuery.Api.Audit;
using ClinQuery.Api.Auth;
using ClinQuery.Api.Data;
using ClinQuery.Api.Models;

namespace ClinQuery.Api.Endpoints;

/// <summary>段階5：抽出した患者の集計（グラフ用）。</summary>
public static class StatsEndpoints
{
    public static IEndpointRouteBuilder MapStatsEndpoints(this IEndpointRouteBuilder app)
    {
        // 人数・男女・年齢の中央値・年代別の人数・月別の受診
        app.MapPost("/api/patients/stats", async (
            PatientStatsRequest request,
            StatsRepository repository,
            AuditLog audit,
            CancellationToken ct) =>
        {
            var errors = CriteriaValidator.Validate(request.Criteria);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var stats = await repository.GetStatsAsync(request.Criteria, ct);
            await audit.WriteAsync(AuditActions.StatsView, new { criteria = request.Criteria }, resultCount: stats.Total);
            return Results.Ok(stats);
        }).RequireAuthorization(Policies.CanViewStats);

        // 1つの検査項目について、抽出した患者の最新値の分布
        app.MapPost("/api/patients/stats/observation", async (
            ObservationStatsRequest request,
            StatsRepository repository,
            AuditLog audit,
            CancellationToken ct) =>
        {
            var errors = CriteriaValidator.Validate(request.Criteria);
            if (string.IsNullOrWhiteSpace(request.Code))
                errors["code"] = ["検査項目を選んでください。"];
            else if (request.Code.Length > 64)
                errors["code"] = ["検査項目のコードが長すぎます。"];

            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var stats = await repository.GetObservationStatsAsync(request.Criteria, request.Code!, ct);
            await audit.WriteAsync(
                AuditActions.ObservationStatsView,
                new { criteria = request.Criteria, code = request.Code },
                resultCount: stats.Patients);
            return Results.Ok(stats);
        }).RequireAuthorization(Policies.CanViewStats);

        return app;
    }
}
