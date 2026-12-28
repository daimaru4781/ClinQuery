using ClinQuery.Api.Auth;
using ClinQuery.Api.Data;

namespace ClinQuery.Api.Endpoints;

/// <summary>条件ビルダーのプルダウン用の一覧。</summary>
public static class LookupEndpoints
{
    public static IEndpointRouteBuilder MapLookupEndpoints(this IEndpointRouteBuilder app)
    {
        // 例: GET /api/conditions?limit=100
        // または  GET /api/conditions?codes=44054006,38341003
        app.MapGet("/api/conditions", async (LookupRepository repository, CancellationToken ct, int limit = 100, string? codes = null) =>
        {
            if (string.IsNullOrWhiteSpace(codes))
            {
                return Results.Ok(await repository.GetConditionsAsync(Math.Clamp(limit, 1, 500), ct));
            }

            if (!LookupCodes.TryParse(codes, out var list, out var error))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["codes"] = [error!] });

            return Results.Ok(await repository.GetConditionsByCodesAsync(list, ct));
        })
        .RequireAuthorization(Policies.CanViewStats);

        // 例: GET /api/observation-codes?limit=100  
        // または  GET /api/observation-codes?codes=44054006,38341003
        app.MapGet("/api/observation-codes", async (LookupRepository repository, CancellationToken ct, int limit = 100, string? codes = null) =>
        {
            // codes が null または空文字列のとき(= コードの指定をしない場合)は、件数指定で抽出する。
            if (string.IsNullOrWhiteSpace(codes))
            {
                return Results.Ok(await repository.GetObservationCodesAsync(Math.Clamp(limit, 1, 500), ct));
            }

            if (!LookupCodes.TryParse(codes, out var list, out var error))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["codes"] = [error!] });

            return Results.Ok(await repository.GetObservationCodesByCodesAsync(list, ct));
        })
        .RequireAuthorization(Policies.CanViewStats);

        // 例: GET /api/medications?limit=100  
        // または  GET /api/medications?codes=44054006,38341003
        app.MapGet("/api/medications", async (LookupRepository repository, CancellationToken ct, int limit = 100, string? codes = null) =>
        {
            // codes が null または空文字列のとき(= コードの指定をしない場合)は、件数指定で抽出する。
            if (string.IsNullOrWhiteSpace(codes))
            {
                return Results.Ok(await repository.GetMedicationsAsync(Math.Clamp(limit, 1, 500), ct));
            }

            if (!LookupCodes.TryParse(codes, out var list, out var error))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["codes"] = [error!] });

            return Results.Ok(await repository.GetMedicationsByCodesAsync(list, ct));
        })
        .RequireAuthorization(Policies.CanViewStats);

        return app;
    }
}
