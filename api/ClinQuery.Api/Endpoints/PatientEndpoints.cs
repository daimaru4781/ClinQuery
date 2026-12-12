using System.Text;
using ClinQuery.Api.Data;
using ClinQuery.Api.Models;

namespace ClinQuery.Api.Endpoints;

public static class PatientEndpoints
{
    private const int MaxPageSize = 100;

    /// <summary>CSV で一度に出力できる人数の上限。</summary>
    public const int MaxExportRows = 100_000;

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

        // 段階5：条件に合う患者を CSV で出力する
        app.MapPost("/api/patients/export", ExportAsync);

        return app;
    }

    private static async Task<IResult> SearchAsync(
        PatientSearchRequest request, PatientRepository repository, CancellationToken ct)
    {
        var errors = CriteriaValidator.Validate(request.Criteria);
        if (request.Page < 1)
            errors["page"] = ["page は 1 以上を指定してください。"];
        if (request.PageSize is < 1 or > MaxPageSize)
            errors["pageSize"] = [$"pageSize は 1〜{MaxPageSize} の範囲で指定してください。"];
        AddSortErrors(request.SortDir, errors);

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        return Results.Ok(await repository.SearchAsync(request, ct));
    }

    private static async Task<IResult> ExportAsync(
        PatientExportRequest request, PatientRepository repository, CancellationToken ct)
    {
        var errors = CriteriaValidator.Validate(request.Criteria);
        var columns = request.Columns ?? [];
        if (columns.Count == 0)
            errors["columns"] = ["出力する項目を1つ以上選んでください。"];
        var unknown = columns.Where(c => !PatientCsv.IsKnownColumn(c)).ToArray();
        if (unknown.Length > 0)
            errors["columns"] = [$"出力できない項目があります: {string.Join(", ", unknown)}"];
        AddSortErrors(request.SortDir, errors);

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        // 上限より1人多く取って、上限を超えているかどうかを見分ける
        var rows = await repository.ListAllAsync(request.Criteria, request.SortBy, request.SortDir, MaxExportRows + 1, ct);
        if (rows.Count > MaxExportRows)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["criteria"] = [$"出力できるのは {MaxExportRows:N0} 人までです。条件を絞り込んでください。"],
            });
        }

        // 先頭に BOM を付けた UTF-8 にする（Excel で開いても文字化けしないように）
        var csv = PatientCsv.Build(rows, columns);
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray();
        var fileName = $"clinquery-patients-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv";

        return Results.File(bytes, "text/csv; charset=utf-8", fileName);
    }

    private static void AddSortErrors(string? sortDir, Dictionary<string, string[]> errors)
    {
        if (sortDir is not null && sortDir is not ("asc" or "desc"))
            errors["sortDir"] = ["sortDir は asc または desc を指定してください。"];
    }
}
