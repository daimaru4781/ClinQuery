using ClinQuery.Api.Data;
using ClinQuery.Api.Models;

namespace ClinQuery.Api.Endpoints;

public static class PatientEndpoints
{
    private const int MaxPageSize = 100;

    public static IEndpointRouteBuilder MapPatientEndpoints(this IEndpointRouteBuilder app)
    {
        // 例: GET /api/patients?gender=F&minAge=40&conditionCode=44054006&page=1&pageSize=20&sortBy=age&sortDir=desc
        app.MapGet("/api/patients", async (
            [AsParameters] PatientSearchQuery query,
            PatientRepository repository,
            CancellationToken ct) =>
        {
            var errors = Validate(query);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var result = await repository.SearchAsync(query, ct);
            return Results.Ok(result);
        });

        return app;
    }

    private static Dictionary<string, string[]> Validate(PatientSearchQuery q)
    {
        var errors = new Dictionary<string, string[]>();

        if (q.Gender is not null && q.Gender is not ("M" or "F"))
            errors["gender"] = ["gender は M または F を指定してください。"];
        if (q.MinAge is < 0 or > 150)
            errors["minAge"] = ["minAge は 0〜150 の範囲で指定してください。"];
        if (q.MaxAge is < 0 or > 150)
            errors["maxAge"] = ["maxAge は 0〜150 の範囲で指定してください。"];
        if (q.MinAge is not null && q.MaxAge is not null && q.MinAge > q.MaxAge)
            errors["minAge"] = ["minAge は maxAge 以下にしてください。"];
        if (q.Page < 1)
            errors["page"] = ["page は 1 以上を指定してください。"];
        if (q.PageSize is < 1 or > MaxPageSize)
            errors["pageSize"] = [$"pageSize は 1〜{MaxPageSize} の範囲で指定してください。"];
        if (q.SortDir is not null && q.SortDir is not ("asc" or "desc"))
            errors["sortDir"] = ["sortDir は asc または desc を指定してください。"];

        return errors;
    }
}
