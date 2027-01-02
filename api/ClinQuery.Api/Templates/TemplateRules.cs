using System.Text;
using ClinQuery.Api.Auth;
using ClinQuery.Api.Models;

namespace ClinQuery.Api.Templates;

public static class TemplateRules
{
    /// <summary>名前の最少文字数</summary>
    private const int MinNameSize = 1;
    /// <summary>名前の最大文字数</summary>
    private const int MaxNameSize = 50;
    /// <summary>説明の最大文字数</summary>
    private const int MaxDescriptionSize = 200;

    /// <summary>1人が保存できるテンプレートの上限。</summary>
    public const int MaxTemplatesPerUser = 100;

    #region 入力値のチェック
    /// <summary>
    /// 入力値に異常がないか確認する。
    /// </summary>
    /// <param name="request">HTTPリクエスト</param>
    /// <returns>入力値の問題点を返す。問題がなければ空。</returns>
    public static Dictionary<string, string[]> ValidateParameter(SaveTemplateRequest request)
    {
        var problems = new Dictionary<string, string[]>();
        var name = (request.Name ?? "").Trim();
        var description = request.Description ?? "";

        // name
        // 前後の空白を除いて1〜50文字
        // 同じ人の中で重複しない（表記ゆれをそろえて比べる）（409）
        // description
        // 200文字まで
        // criteria
        //空でない
        // 1人100件まで
        if (name.Length is < MinNameSize or > MaxNameSize)
            problems["name"] = [$"テンプレート名は{MinNameSize}〜{MaxNameSize}文字で入力してください。"];
        if (description.Length > MaxDescriptionSize)
            problems["description"] = [$"説明は{MaxDescriptionSize}文字以内で入力してください。"];
        if (request.Criteria is null or GroupCriterion { Children.Count: 0 })
            problems["criteria"] = ["条件が空のテンプレートは保存できません。"];

        return problems;
    }
    #endregion

    #region 条件の木から、病名・検査・処方のコードを種類ごとに取り出す（入れ子・除外の中も）。
    public sealed record CodeRefs(
    IReadOnlySet<string> Conditions, IReadOnlySet<string> Observations, IReadOnlySet<string> Medications);

    /// <summary>
    /// 条件の木から、病名・検査・処方のコードを種類ごとに取り出す（入れ子・除外の中も）。
    /// </summary>
    /// <param name="root">パラメータ：creteria</param>
    /// <returns></returns>
    public static CodeRefs CollectCodes(Criterion? root)
    {
        var conditions = new HashSet<string>();
        var observations = new HashSet<string>();
        var medications = new HashSet<string>();

        void Walk(Criterion criterion)
        {
            switch (criterion)
            {
                case GroupCriterion group:
                    foreach (var child in group.Children) Walk(child);
                    break;
                case ConditionCriterion { Code: { } code }:
                    conditions.Add(code);
                    break;
                case ObservationCriterion { Code: { } code }:
                    observations.Add(code);
                    break;
                case MedicationCriterion { Code: { } code }:
                    medications.Add(code);
                    break;
            }
        }

        if (root is not null) Walk(root);
        return new CodeRefs(conditions, observations, medications);
    }
    #endregion

    #region 同じ人の中で名前が重複していないか確認する。
    /// <summary>
    /// 名前の重複を判定するためにそろえる（NFKC 正規化・前後の空白除去・小文字化）。
    /// 結果は criteria_templates.name_key に保存する。
    /// </summary>
    public static string NormalizeName(string? name) =>
        (name ?? "").Normalize(NormalizationForm.FormKC).Trim().ToLowerInvariant();
    #endregion

    #region same_key（正規化済みのテンプレート名）が重複していないか確認する。
    /// <summary>
    /// 病名/検査/処方データをもとにlabel_code（code:description）を作成する。
    /// 完成系
    ///  {
    ///    "condition:44054006": "Diabetes mellitus type 2 (disorder)",
    ///     "observation:4548-4": "Hemoglobin A1c/Hemoglobin.total in Blood"
    ///  }
    /// </summary>
    /// <param name="conditions">病名データ</param>
    /// <param name="observations">検査データ</param>
    /// <param name="medications">処方データ</param>
    /// <returns></returns>
    public static Dictionary<string, string> BuildCodeLabels(
        IReadOnlyList<CodeSummary> conditions,
        IReadOnlyList<CodeSummary> observations,
        IReadOnlyList<CodeSummary> medications
    )
    {
        var labels = new Dictionary<string, string>();
        foreach (var c in conditions) labels[$"condition:{c.Code}"] = c.Description;
        foreach (var o in observations) labels[$"observation:{o.Code}"] = o.Description;
        foreach (var m in medications) labels[$"medication:{m.Code}"] = m.Description;

        return labels;
    }
    #endregion

    #region 承認権限の判定
    public static bool CanEdit(long ownerUserId, long userId) => ownerUserId == userId;

    public static bool CanDelete(long ownerUserId, bool isShared, long userId, string role) =>
        ownerUserId == userId || (isShared && role == Roles.Admin);
    #endregion
}
