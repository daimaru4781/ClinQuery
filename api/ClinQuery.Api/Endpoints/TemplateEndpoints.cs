using ClinQuery.Api.Audit;
using ClinQuery.Api.Auth;
using ClinQuery.Api.Data;
using ClinQuery.Api.Models;
using System.Globalization;
using System.Security.Claims;
using ClinQuery.Api.Templates;
using System.Text.Json;

namespace ClinQuery.Api.Endpoints;

public static class TemplateEndpoints
{

    public static IEndpointRouteBuilder MapTemplateEndpoints(this IEndpointRouteBuilder app)
    {
        // 段階2:保存済みのテンプレートを取得し、一覧表示する
        app.MapGet("/api/criteria-templates", (
            ClaimsPrincipal principal,
            TemplateRepository repository,
            CancellationToken ct) => GetAllForOwnerAsync(principal, repository, ct))
            .RequireAuthorization(Policies.CanViewStats);
        
        // 段階1:今の条件をテンプレートとして保存する
        app.MapPost("/api/criteria-templates", (
            SaveTemplateRequest request,
            ClaimsPrincipal principal,
            TemplateRepository repository,
            LookupRepository lookups,
            AuditLog audit,
            CancellationToken ct) => CreateAsync(request, principal, repository, lookups, audit, ct))
            .RequireAuthorization(Policies.CanViewStats);



        return app;
    }

    #region POST /api/criteria-templates処理
    /// <summary>
    /// POST /api/criteria-templates
    /// </summary>
    /// <param name="request">保存するテンプレートの情報</param>
    /// <param name="principal">認証されたユーザーの情報</param>
    /// <param name="repository">TemplateRepositoryのインスタンス</param>
    /// <param name="lookups">LookupRepositoryのインスタンス</param>
    /// <param name="audit">AuditLogのインスタンス</param>
    /// <param name="ct">キャンセルトークン</param>
    /// <returns></returns>
    private static async Task<IResult> CreateAsync(
        SaveTemplateRequest request,
        ClaimsPrincipal principal,
        TemplateRepository repository,
        LookupRepository lookups,
        AuditLog audit, CancellationToken ct)
    {
        // 抽出条件のルール
        var criteriaErrors = CriteriaValidator.Validate(request.Criteria);
        if (criteriaErrors.Count > 0)
        {
            return Results.ValidationProblem(criteriaErrors);
        }

        // 入力値チェック
        var paramErrors = TemplateRules.ValidateParameter(request);
        if (paramErrors.Count > 0)
        {
            return Results.ValidationProblem(paramErrors);
        }

        // パラメータから取得した値の再定義
        // 同じ人の名前に重複がないか、テンプレートの件数が多すぎないか確認する。
        var name = request.Name!.Trim();
        var description = request.Description ?? "";
        var ownerUserId = long.Parse(
            principal.FindFirst(ClaimTypes.NameIdentifier)!.Value, CultureInfo.InvariantCulture);
        var ownerDisplayName = principal.FindFirst(AppClaims.DisplayName)!.Value;
        var ownerUserName = principal.FindFirst(ClaimTypes.Name)!.Value;
        var nameKey = TemplateRules.NormalizeName(name);

        var (total, nameExists) = await repository.CountForOwnerAsync(ownerUserId, nameKey, null, ct);

        if (nameExists)
            return DuplicateName(name);

        if (total >= TemplateRules.MaxTemplatesPerUser)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["templates"] = [$"テンプレートは1人{TemplateRules.MaxTemplatesPerUser}件まで保存できます。使わないものを削除してください。"],
            });
        }

        // DBからcreteriaの条件に沿った病名/検査/処方のコードを取得する。
        // 取得した病名/検査/処方のコードが、creteriaの条件で指定されたコードと一致しているか確認する。 
        IReadOnlyList<string> missingConditions = [];
        IReadOnlyList<string> missingObservations = [];
        IReadOnlyList<string> missingMedications = [];

        var refs = TemplateRules.CollectCodes(request.Criteria);
        var foundConditions = await lookups.GetConditionsByCodesAsync([.. refs.Conditions], ct);
        if (refs.Conditions.Count != 0) missingConditions = refs.Conditions.Except(foundConditions.Select(f => f.Code)).ToList();

        var foundObservations = await lookups.GetObservationCodesByCodesAsync([.. refs.Observations], ct);
        if (refs.Observations.Count != 0) missingObservations = refs.Observations.Except(foundObservations.Select(f => f.Code)).ToList();

        var foundMedications = await lookups.GetMedicationsByCodesAsync([.. refs.Medications], ct);
        if (refs.Medications.Count != 0) missingMedications = refs.Medications.Except(foundMedications.Select(f => f.Code)).ToList();

        var labels = missingConditions.Select(c => $"病名 {c}")
            .Concat(missingObservations.Select(c => $"検査 {c}"))
            .Concat(missingMedications.Select(c => $"処方薬 {c}"))
            .ToList();

        if (labels.Count > 0)
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["criteria"] = [$"今のデータにない病名・検査・処方が含まれています: {string.Join("、", labels)}。条件を見直してから保存してください。"],
            });

        // code_labels作成/テンプレートの保存
        var codeLabels = TemplateRules.BuildCodeLabels(foundConditions, foundObservations, foundMedications);
        var saved = await repository.InsertAsync(
            ownerUserId, name,
            nameKey, description,
            request.Criteria!, request.IsShared,
            codeLabels, ct
        );
        if (saved is null) return DuplicateName(name);

        // レスポンス作成
        var response = new CriteriaTemplateResponse(
            saved.Id, name, description, request.IsShared,
            IsMine: true, CanEdit: true, CanDelete: true,
            ownerUserName, ownerDisplayName,
            request.Criteria!, codeLabels, saved.Version, saved.UpdatedAt
        );

        // 監査ログを記録する。
        await audit.WriteAsync(AuditActions.TemplateCreate, new { templateId = saved.Id, name, request.IsShared, criteria = request.Criteria });
        return Results.Created((string?)null, response);
    }
    #endregion

    #region 同じ人の中で名前が重複したときの応答（409）
    /// <summary>
    /// 同じ人の中で名前が重複したときの応答（409）。
    /// </summary>
    /// <param name="name">同じ人の中で重複した名前</param>
    /// <returns>409 Conflict</returns>
    private static IResult DuplicateName(string name) =>
        Results.ValidationProblem(
            new Dictionary<string, string[]>
            {
                ["name"] = [$"同じ名前のテンプレートがすでにあります:「{name}」"],
            },
            statusCode: StatusCodes.Status409Conflict);
    #endregion

    #region GET /api/criteria-templates処理
    /// <summary>
    /// GET /api/criteria-templates
    /// </summary>
    /// <param name="principal">認証されたユーザーの情報</param>
    /// <param name="repository">TemplateRepositoryのインスタンス</param>
    /// <param name="ct">キャンセルトークン</param>
    /// <returns></returns>
    private static async Task<IResult> GetAllForOwnerAsync(
        ClaimsPrincipal principal,
        TemplateRepository repository,
        CancellationToken ct)
    {
        var ownerUserId = long.Parse(
            principal.FindFirst(ClaimTypes.NameIdentifier)!.Value, CultureInfo.InvariantCulture);
        var role = principal.FindFirst(ClaimTypes.Role)?.Value;

        // 作成者のテンプレートをすべて取得する。
        var templates = await repository.GetAllForOwnerAsync(ownerUserId, ct);

        // レスポンスを作成する。
        var response = templates.Select(t => new CriteriaTemplateResponse(
            t.Id,
            t.Name,
            t.Description,
            t.IsShared,
            IsMine: t.OwnerUserId == ownerUserId,
            CanEdit: TemplateRules.CanEdit(t.OwnerUserId, ownerUserId),
            CanDelete: TemplateRules.CanDelete(t.OwnerUserId, t.IsShared, ownerUserId, role),
            t.OwnerUserName,
            t.OwnerDisplayName,
            JsonSerializer.Deserialize<Criterion>(t.Criteria, repository.JsonOptions)!,
            JsonSerializer.Deserialize<Dictionary<string, string>>(t.CodeLabels, repository.JsonOptions),
            t.Version,
            t.UpdatedAt
        )).ToList();

        return Results.Ok(response);
    }
    #endregion
}
