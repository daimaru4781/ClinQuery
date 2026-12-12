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
            CancellationToken ct) =>
        {
            var errors = CriteriaValidator.Validate(request.Criteria);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            return Results.Ok(await repository.GetStatsAsync(request.Criteria, ct));
        });

        // 1つの検査項目について、抽出した患者の最新値の分布
        app.MapPost("/api/patients/stats/observation", async (
            ObservationStatsRequest request,
            StatsRepository repository,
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

            return Results.Ok(await repository.GetObservationStatsAsync(request.Criteria, request.Code!, ct));
        });

        return app;
    }
}
