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

            var list = codes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct()
                .ToArray();

            if (list.Length == 0) return Results.BadRequest("codes にコードが入っていません。");
            if (list.Length > 50) return Results.BadRequest("codes は50個までです。");
            if (list.Any(c => c.Length > 64)) return Results.BadRequest("コードが長すぎます。"); 
    
            return Results.Ok(await repository.GetConditionsByCodesAsync(list, ct));
        })
        .RequireAuthorization(Policies.CanViewStats);

        // 例: GET /api/observations-codes?limit=100  
        // または  GET /api/observations-codes?codes=44054006,38341003
        app.MapGet("/api/observations-codes", async (LookupRepository repository, CancellationToken ct, int limit = 100, string? codes = null) =>
        {
            // codes が null または空文字列のとき(= コードの指定をしない場合)は、件数指定で抽出する。
            if (string.IsNullOrWhiteSpace(codes))
            {
                return Results.Ok(await repository.GetObservationCodesAsync(Math.Clamp(limit, 1, 500), ct));
            }

            var list = codes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct()
                .ToArray();

            if (list.Length == 0) return Results.BadRequest("codes にコードが入っていません。");
            if (list.Length > 50) return Results.BadRequest("codes は50個までです。");
            if (list.Any(c => c.Length > 64)) return Results.BadRequest("コードが長すぎます。"); 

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

            var list = codes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct()
                .ToArray();

            if (list.Length == 0) return Results.BadRequest("codes にコードが入っていません。");
            if (list.Length > 50) return Results.BadRequest("codes は50個までです。");
            if (list.Any(c => c.Length > 64)) return Results.BadRequest("コードが長すぎます。"); 

            return Results.Ok(await repository.GetMedicationsByCodesAsync(list, ct));
        })
        .RequireAuthorization(Policies.CanViewStats);

        return app;
    }
}
