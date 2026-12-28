using System.Globalization;
using ClinQuery.Api.Models;

namespace ClinQuery.Api.Data;

/// <summary>WHERE 句の SQL と、それに渡すパラメータ。</summary>
public sealed record CriteriaSql(string Where, IReadOnlyDictionary<string, object?> Parameters);

/// <summary>
/// 抽出条件の木を、パラメータ化した SQL の WHERE 句に変換する。
/// 患者テーブルの別名は p。
///
/// 安全のための約束ごと:
///   - 画面から来た値（コード・数値・日付）はすべてパラメータ（@c0, @c1 …）で渡す。
///   - SQL に直接書くのは、このクラスの中に固定で書いた断片だけ。
///     比較演算子も enum から決まった文字列に変換する。
/// 入力の妥当性（コードが空でないか等）は CriteriaValidator で先に確認しておくこと。
/// </summary>
public sealed class CriteriaSqlBuilder
{
    /// <summary>年齢。死亡日があれば死亡時点、なければ今日時点。</summary>
    public const string AgeExpression =
        "date_part('year', age(coalesce(p.death_date, current_date), p.birth_date))::int";

    private readonly Dictionary<string, object?> _parameters = new();

    private CriteriaSqlBuilder()
    {
    }

    /// <summary>
    /// WHERE 句の SQL と、それに渡すパラメータをまとめる。
    /// </summary>
    /// <param name="root">criteria</param>
    /// <returns>WHERE 句の SQL と、それに渡すパラメータをまとめたもの</returns>
    public static CriteriaSql Build(Criterion? root)
    {
        var builder = new CriteriaSqlBuilder();
        var where = root is null ? "TRUE" : builder.Visit(root);
        return new CriteriaSql(where, builder._parameters);
    }

    private string Visit(Criterion criterion)
    {
        var sql = criterion switch
        {
            GroupCriterion group => Group(group),
            GenderCriterion gender => $"p.gender = {Param(gender.Value)}",
            AgeCriterion age => Age(age),
            ConditionCriterion condition => Exists(
                table: "conditions c",
                codeColumn: "c.code",
                code: condition.Code,
                dateColumn: "c.start_date",
                period: condition.Period),
            ObservationCriterion observation => Exists(
                table: "observations o",
                codeColumn: "o.code",
                code: observation.Code,
                dateColumn: "o.observed_at",
                period: observation.Period,
                extra: () => $"o.value_num {Operator(observation.Comparator)} {Param(observation.Value)}"),
            MedicationCriterion medication => Exists(
                table: "medications m",
                codeColumn: "m.code",
                code: medication.Code,
                dateColumn: "m.start_at",
                period: medication.Period),
            _ => throw new ArgumentException($"未対応の条件です: {criterion.GetType().Name}", nameof(criterion)),
        };

        return criterion.Negate ? $"NOT ({sql})" : sql;
    }

    private string Group(GroupCriterion group)
    {
        if (group.Children.Count == 0)
        {
            // 何も指定していないグループ: AND なら全員、OR なら誰も該当しない
            return group.Operator == LogicalOperator.And ? "TRUE" : "FALSE";
        }

        var separator = group.Operator == LogicalOperator.And ? " AND " : " OR ";
        var parts = group.Children.Select(Visit);
        return "(" + string.Join(separator, parts) + ")";
    }

    private string Age(AgeCriterion age)
    {
        var parts = new List<string>();
        if (age.Min is not null) parts.Add($"{AgeExpression} >= {Param(age.Min.Value)}");
        if (age.Max is not null) parts.Add($"{AgeExpression} <= {Param(age.Max.Value)}");
        return parts.Count == 0 ? "TRUE" : "(" + string.Join(" AND ", parts) + ")";
    }

    // 「患者 p に、条件を満たす行が1件でもある」を EXISTS で表す。
    // 期間は日付の両端を含む（to の日の 23:59 まで）。
    // extra は追加の条件。パラメータ番号が SQL に出てくる順になるよう、コードの後で組み立てる。
    private string Exists(string table, string codeColumn, string? code, string dateColumn, Period? period, Func<string>? extra = null)
    {
        var alias = table[(table.IndexOf(' ') + 1)..];
        var conditions = new List<string>
        {
            $"{alias}.patient_id = p.id",
            $"{codeColumn} = {Param(code)}",
        };
        if (extra is not null) conditions.Add(extra());
        if (period?.From is { } from) conditions.Add($"{dateColumn} >= CAST({Param(FormatDate(from))} AS date)");
        if (period?.To is { } to) conditions.Add($"{dateColumn} < CAST({Param(FormatDate(to))} AS date) + 1");

        return $"EXISTS (SELECT 1 FROM {table} WHERE {string.Join(" AND ", conditions)})";
    }

    private static string Operator(Comparator? comparator) => comparator switch
    {
        Comparator.Gt => ">",
        Comparator.Gte => ">=",
        Comparator.Lt => "<",
        Comparator.Lte => "<=",
        Comparator.Eq => "=",
        _ => throw new ArgumentException("比較演算子が指定されていません。", nameof(comparator)),
    };

    // 日付は文字列で渡して SQL 側で date に変換する（ドライバーの型の違いに左右されないように）
    private static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private string Param(object? value)
    {
        var name = $"c{_parameters.Count}";
        _parameters[name] = value;
        return "@" + name;
    }
}
