using ClinQuery.Api.Models;

namespace ClinQuery.Api.Data;

/// <summary>
/// 抽出条件の木を検査し、問題があれば「場所 → メッセージ」の形で返す。
/// 場所は "criteria.children[1].value" のように、JSON の中の位置で表す。
/// </summary>
public static class CriteriaValidator
{
    /// <summary>グループの入れ子の深さの上限（いちばん外側を 1 と数える）。</summary>
    public const int MaxDepth = 4;

    /// <summary>条件の数（グループも含む）の上限。重すぎる SQL を作らせないため。</summary>
    public const int MaxNodes = 50;

    public static Dictionary<string, string[]> Validate(Criterion? root, string path = "criteria")
    {
        var errors = new Dictionary<string, List<string>>();
        if (root is not null)
        {
            var count = 0;
            Visit(root, path, depth: 1, isRoot: true, errors, ref count);
            if (count > MaxNodes)
            {
                AddError(errors, path, $"条件の数が多すぎます（{count}件）。{MaxNodes}件以下にしてください。");
            }
        }
        return errors.ToDictionary(e => e.Key, e => e.Value.ToArray());
    }

    private static void Visit(
        Criterion criterion, string path, int depth, bool isRoot,
        Dictionary<string, List<string>> errors, ref int count)
    {
        count++;

        switch (criterion)
        {
            case GroupCriterion group:
                if (depth > MaxDepth)
                {
                    AddError(errors, path, $"グループの入れ子は{MaxDepth}段までです。");
                    return;
                }
                if (!isRoot && group.Children.Count == 0)
                {
                    AddError(errors, path, "空のグループがあります。条件を追加するか、グループを削除してください。");
                }
                for (var i = 0; i < group.Children.Count; i++)
                {
                    Visit(group.Children[i], $"{path}.children[{i}]", depth + 1, isRoot: false, errors, ref count);
                }
                break;

            case GenderCriterion gender:
                if (gender.Value is not ("M" or "F"))
                    AddError(errors, $"{path}.value", "性別は M または F を指定してください。");
                break;

            case AgeCriterion age:
                if (age.Min is null && age.Max is null)
                    AddError(errors, path, "年齢の下限か上限のどちらかを入力してください。");
                if (age.Min is < 0 or > 150)
                    AddError(errors, $"{path}.min", "年齢の下限は 0〜150 で指定してください。");
                if (age.Max is < 0 or > 150)
                    AddError(errors, $"{path}.max", "年齢の上限は 0〜150 で指定してください。");
                if (age.Min > age.Max)
                    AddError(errors, $"{path}.min", "年齢の下限が上限より大きくなっています。");
                break;

            case ConditionCriterion condition:
                RequireCode(condition.Code, "病名", path, errors);
                CheckPeriod(condition.Period, path, errors);
                break;

            case ObservationCriterion observation:
                RequireCode(observation.Code, "検査項目", path, errors);
                if (observation.Comparator is null)
                    AddError(errors, $"{path}.comparator", "比較の方法（以上・未満など）を選んでください。");
                if (observation.Value is null)
                    AddError(errors, $"{path}.value", "検査値を入力してください。");
                CheckPeriod(observation.Period, path, errors);
                break;

            case MedicationCriterion medication:
                RequireCode(medication.Code, "処方薬", path, errors);
                CheckPeriod(medication.Period, path, errors);
                break;

            default:
                AddError(errors, $"{path}.type", "条件の種類（type）が指定されていないか、不明な種類です。");
                break;
        }
    }

    private static void RequireCode(string? code, string label, string path, Dictionary<string, List<string>> errors)
    {
        if (string.IsNullOrWhiteSpace(code))
            AddError(errors, $"{path}.code", $"{label}を選んでください。");
        else if (code.Length > 64)
            AddError(errors, $"{path}.code", $"{label}のコードが長すぎます。");
    }

    private static void CheckPeriod(Period? period, string path, Dictionary<string, List<string>> errors)
    {
        if (period?.From is { } from && period.To is { } to && from > to)
            AddError(errors, $"{path}.period", "期間の開始日が終了日より後になっています。");
    }

    private static void AddError(Dictionary<string, List<string>> errors, string key, string message)
    {
        if (!errors.TryGetValue(key, out var list))
        {
            list = [];
            errors[key] = list;
        }
        list.Add(message);
    }
}
