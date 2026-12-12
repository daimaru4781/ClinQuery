using ClinQuery.Api.Data;
using ClinQuery.Api.Models;

namespace ClinQuery.Api.Endpoints;

public static class PatientEndpoints
{
    private const int MaxPageSize = 100;

    public static IEndpointRouteBuilder MapPatientEndpoints(this IEndpointRouteBuilder app)
    {
        // 段階4：条件ビルダーで作った条件（JSON）で検索する
        app.MapPost("/api/patients/search", (
            PatientSearchRequest request,
            PatientRepository repository,
            CancellationToken ct) => SearchAsync(request, repository, ct));

        // 段階2：固定の条件で検索する（curl で試しやすいので残しておく）
        // 例: GET /api/patients?gender=F&minAge=40&conditionCode=44054006&sortBy=age&sortDir=desc
        app.MapGet("/api/patients", (
            [AsParameters] PatientSearchQuery query,
            PatientRepository repository,
            CancellationToken ct) => SearchAsync(query.ToRequest(), repository, ct));

        return app;
    }

    private static async Task<IResult> SearchAsync(
        PatientSearchRequest request, PatientRepository repository, CancellationToken ct)
    {
        var errors = ValidatePaging(request);
        foreach (var (key, messages) in CriteriaValidator.Validate(request.Criteria))
        {
            errors[key] = messages;
        }
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        return Results.Ok(await repository.SearchAsync(request, ct));
    }

    private static Dictionary<string, string[]> ValidatePaging(PatientSearchRequest r)
    {
        var errors = new Dictionary<string, string[]>();

        if (r.Page < 1)
            errors["page"] = ["page は 1 以上を指定してください。"];
        if (r.PageSize is < 1 or > MaxPageSize)
            errors["pageSize"] = [$"pageSize は 1〜{MaxPageSize} の範囲で指定してください。"];
        if (r.SortDir is not null && r.SortDir is not ("asc" or "desc"))
            errors["sortDir"] = ["sortDir は asc または desc を指定してください。"];

        return errors;
    }
}
