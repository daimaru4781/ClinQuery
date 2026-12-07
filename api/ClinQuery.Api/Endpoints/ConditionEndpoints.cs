using ClinQuery.Api.Data;

namespace ClinQuery.Api.Endpoints;

public static class ConditionEndpoints
{
    public static IEndpointRouteBuilder MapConditionEndpoints(this IEndpointRouteBuilder app)
    {
        // 例: GET /api/conditions?limit=50
        app.MapGet("/api/conditions", async (
            ConditionRepository repository,
            CancellationToken ct,
            int limit = 50) =>
        {
            limit = Math.Clamp(limit, 1, 200);
            return Results.Ok(await repository.GetTopAsync(limit, ct));
        });

        return app;
    }
}
