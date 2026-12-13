using ClinQuery.Api.Audit;
using ClinQuery.Api.Auth;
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
            AuditLog audit,
            CancellationToken ct) => SearchAsync(request, repository, audit, ct))
            .RequireAuthorization(Policies.CanViewPatients);

        // 段階2：固定の条件で検索する（curl で試しやすいので残しておく）
        // 例: GET /api/patients?gender=F&minAge=40&conditionCode=44054006&sortBy=age&sortDir=desc
        app.MapGet("/api/patients", (
            [AsParameters] PatientSearchQuery query,
            PatientRepository repository,
            AuditLog audit,
            CancellationToken ct) => SearchAsync(query.ToRequest(), repository, audit, ct))
            .RequireAuthorization(Policies.CanViewPatients);

        // 段階5：条件に合う患者を CSV で出力する
        app.MapPost("/api/patients/export", ExportAsync)
            .RequireAuthorization(Policies.CanViewPatients);

        return app;
    }

    private static async Task<IResult> SearchAsync(
        PatientSearchRequest request, PatientRepository repository, AuditLog audit, CancellationToken ct)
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

        var result = await repository.SearchAsync(request, ct);

        // 誰が、どんな条件で、何人分の一覧を見たか（ページをめくるたびに記録する）
        await audit.WriteAsync(
            AuditActions.PatientSearch,
            new { criteria = request.Criteria, request.Page, request.PageSize, request.SortBy, request.SortDir },
            resultCount: result.Total);

        return Results.Ok(result);
    }

    private static async Task<IResult> ExportAsync(
        PatientExportRequest request,
        PatientRepository repository,
        AuditLog audit,
        IConfiguration configuration,
        HttpContext http,
        CancellationToken ct)
    {
        var errors = CriteriaValidator.Validate(request.Criteria);
        var columns = request.Columns ?? [];
        if (columns.Count == 0)
            errors["columns"] = ["出力する項目を1つ以上選んでください。"];
        var unknown = columns.Where(c => !PatientCsv.IsKnownColumn(c)).ToArray();
        if (unknown.Length > 0)
            errors["columns"] = [$"出力できない項目があります: {string.Join(", ", unknown)}"];
        AddSortErrors(request.SortDir, errors);

        var anonymization = request.Anonymization;
        var secret = configuration["Anonymization:Secret"];
        AddAnonymizationErrors(anonymization, secret, errors);

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        // 上限より1人多く取って、上限を超えているかどうかを見分ける
        var patients = await repository.ListAllAsync(request.Criteria, request.SortBy, request.SortDir, MaxExportRows + 1, ct);
        if (patients.Count > MaxExportRows)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["criteria"] = [$"出力できるのは {MaxExportRows:N0} 人までです。条件を絞り込んでください。"],
            });
        }

        var result = Anonymizer.Apply(patients.Select(PatientCsv.ToValues), columns, anonymization, secret);
        if (patients.Count > 0 && result.Rows.Count == 0)
        {
            // 空の CSV を渡しても役に立たないので、どうすればよいかを返す（データは出ていないので記録はしない）
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["anonymization.minGroupSize"] =
                [
                    $"少人数の除外で {patients.Count:N0} 人全員が除かれるため、出力できません。"
                    + "生年月日を出力しない、日付や年齢をもっと粗くする、除外の人数を小さくする、などで属性の組み合わせを減らしてください。",
                ],
            });
        }

        // 記録できなければ CSV は渡さない（記録が先、データが後）。鍵そのものは記録しない
        await audit.WriteAsync(
            AuditActions.PatientExport,
            new
            {
                criteria = request.Criteria,
                columns,
                request.SortBy,
                request.SortDir,
                anonymization,
                matched = patients.Count,
                removed = result.RemovedCount,
            },
            resultCount: result.Rows.Count);

        // 少人数のため除いた人数を画面に知らせる
        http.Response.Headers["X-Removed-Count"] = result.RemovedCount.ToString(System.Globalization.CultureInfo.InvariantCulture);

        // 先頭に BOM を付けた UTF-8 にする（Excel で開いても文字化けしないように）
        var csv = PatientCsv.BuildFromValues(result.Rows, columns);
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray();
        var fileName = $"clinquery-patients-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv";

        return Results.File(bytes, "text/csv; charset=utf-8", fileName);
    }

    private static void AddAnonymizationErrors(ExportAnonymization? options, string? secret, Dictionary<string, string[]> errors)
    {
        if (options is null)
        {
            return;
        }

        if (options.IdMode == IdMode.Pseudonym)
        {
            var recipient = Anonymizer.NormalizeRecipient(options.Recipient ?? "");
            if (recipient.Length is 0 or > 100)
                errors["anonymization.recipient"] = ["仮ID にするときは、提供先の名前（100文字まで）を入力してください。提供先ごとに別の仮ID になります。"];
            if (string.IsNullOrEmpty(secret) || secret.Length < Anonymizer.MinSecretLength)
                errors["anonymization.idMode"] =
                    [$"仮ID を作るための秘密の鍵が設定されていません。.env の ANONYMIZATION_SECRET に {Anonymizer.MinSecretLength} 文字以上のランダムな文字列を設定してください。"];
        }

        if (options.MinGroupSize is < 2 or > 100)
            errors["anonymization.minGroupSize"] = ["少人数の除外の人数は 2〜100 で指定してください。"];
    }

    private static void AddSortErrors(string? sortDir, Dictionary<string, string[]> errors)
    {
        if (sortDir is not null && sortDir is not ("asc" or "desc"))
            errors["sortDir"] = ["sortDir は asc または desc を指定してください。"];
    }
}
