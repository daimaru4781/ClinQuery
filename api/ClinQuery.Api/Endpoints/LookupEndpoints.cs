using ClinQuery.Api.Auth;
using ClinQuery.Api.Data;

namespace ClinQuery.Api.Endpoints;

/// <summary>条件ビルダーのプルダウン用の一覧。</summary>
public static class LookupEndpoints
{
    public static IEndpointRouteBuilder MapLookupEndpoints(this IEndpointRouteBuilder app)
    {
        // 例: GET /api/conditions?limit=100
        app.MapGet("/api/conditions", async (LookupRepository repository, CancellationToken ct, int limit = 100) =>
            Results.Ok(await repository.GetConditionsAsync(Math.Clamp(limit, 1, 500), ct)))
            .RequireAuthorization(Policies.CanViewStats);

        // 例: GET /api/observation-codes?limit=100
        app.MapGet("/api/observation-codes", async (LookupRepository repository, CancellationToken ct, int limit = 100) =>
            Results.Ok(await repository.GetObservationCodesAsync(Math.Clamp(limit, 1, 500), ct)))
            .RequireAuthorization(Policies.CanViewStats);

        // 例: GET /api/medications?limit=100
        app.MapGet("/api/medications", async (LookupRepository repository, CancellationToken ct, int limit = 100) =>
            Results.Ok(await repository.GetMedicationsAsync(Math.Clamp(limit, 1, 500), ct)))
            .RequireAuthorization(Policies.CanViewStats);

        return app;
    }
}
