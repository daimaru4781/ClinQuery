using ClinQuery.Api.Auth;
using ClinQuery.Api.Data;
using ClinQuery.Api.Models;

namespace ClinQuery.Api.Endpoints;

/// <summary>条件ビルダーのプルダウン用の一覧。</summary>
public static class LookupEndpoints
{
    public static IEndpointRouteBuilder MapLookupEndpoints(this IEndpointRouteBuilder app)
    {
        // 例: GET /api/conditions?limit=100
        app.MapGet("/api/conditions", (LookupRepository r, CancellationToken ct, int limit = 100, string? codes = null) =>
                ListOrByCodes(codes, limit, l => r.GetConditionsAsync(l, ct), c => r.GetConditionsByCodesAsync(c, ct)))
            .RequireAuthorization(Policies.CanViewStats);

        // 例: GET /api/observation-codes?limit=100
        app.MapGet("/api/observation-codes", (LookupRepository r, CancellationToken ct, int limit = 100, string? codes = null) =>
            ListOrByCodes(codes, limit, l => r.GetObservationCodesAsync(l, ct), c => r.GetObservationCodesByCodesAsync(c, ct)))
            .RequireAuthorization(Policies.CanViewStats);

        // 例: GET /api/medications?limit=100
        app.MapGet("/api/medications", (LookupRepository r, CancellationToken ct, int limit = 100, string? codes = null) =>
            ListOrByCodes(codes, limit, l => r.GetMedicationsAsync(l, ct), c => r.GetMedicationsByCodesAsync(c, ct)))
            .RequireAuthorization(Policies.CanViewStats);

        return app;
    }

    static async Task<IResult> ListOrByCodes(
        string? codes, int limit,
        Func<int, Task<IReadOnlyList<CodeSummary>>> byLimit,
        Func<string[], Task<IReadOnlyList<CodeSummary>>> byCodes)
    {
        if (string.IsNullOrWhiteSpace(codes))
            return Results.Ok(await byLimit(Math.Clamp(limit, 1, 500)));

        if (!LookupCodes.TryParse(codes, out var list, out var error))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["codes"] = [error!] });

        return Results.Ok(await byCodes(list));
    }
}
