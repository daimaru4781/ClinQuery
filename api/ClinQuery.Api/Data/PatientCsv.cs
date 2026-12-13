using System.Globalization;
using System.Text;
using ClinQuery.Api.Models;

namespace ClinQuery.Api.Data;

/// <summary>患者一覧を CSV にする。出力できる列はここに書いたものだけ。</summary>
public static class PatientCsv
{
    public sealed record Column(string Key, string Header, Func<PatientListItem, string?> Value);

    /// <summary>出力できる列。キーは画面の一覧の列 id と同じ。この順番で出力する。</summary>
    public static readonly IReadOnlyList<Column> Columns =
    [
        new("id", "患者ID", p => p.Id.ToString()),
        new("gender", "性別", p => p.Gender switch { "F" => "女性", "M" => "男性", _ => p.Gender }),
        new("birthDate", "生年月日", p => p.BirthDate),
        new("age", "年齢", p => p.Age.ToString(CultureInfo.InvariantCulture)),
        new("conditionCount", "病名数", p => p.ConditionCount.ToString(CultureInfo.InvariantCulture)),
        new("lastEncounterAt", "最終受診日", p => p.LastEncounterAt?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        new("deathDate", "死亡日", p => p.DeathDate),
    ];

    public static bool IsKnownColumn(string key) => Columns.Any(c => c.Key == key);

    /// <summary>1人分の全項目を「列のキー → 出力する文字列」にする（匿名化はこの形に対して行う）。</summary>
    public static Dictionary<string, string?> ToValues(PatientListItem patient) =>
        Columns.ToDictionary(c => c.Key, c => c.Value(patient));

    /// <summary>
    /// 選ばれた列だけを、決まった順番で出力する。改行は CRLF（Excel で開いたときに崩れないように）。
    /// 文字コードの BOM は呼び出し側で付ける。
    /// </summary>
    public static string Build(IEnumerable<PatientListItem> rows, IReadOnlyCollection<string> keys) =>
        BuildFromValues(rows.Select(ToValues), keys);

    /// <summary>「列のキー → 値」の行を CSV にする。</summary>
    public static string BuildFromValues(IEnumerable<IReadOnlyDictionary<string, string?>> rows, IReadOnlyCollection<string> keys)
    {
        var columns = Columns.Where(c => keys.Contains(c.Key)).ToArray();
        var csv = new StringBuilder();

        csv.Append(string.Join(',', columns.Select(c => Escape(c.Header)))).Append("\r\n");
        foreach (var row in rows)
        {
            csv.Append(string.Join(',', columns.Select(c => Escape(row.GetValueOrDefault(c.Key))))).Append("\r\n");
        }
        return csv.ToString();
    }

    /// <summary>
    /// CSV の1つの値を書き出せる形にする。
    /// - カンマ・ダブルクォート・改行を含むときは "…" で囲み、中の " は "" にする
    /// - = + - @ で始まる値は、Excel で数式として実行されないよう先頭に ' を付ける（CSV インジェクション対策）
    /// </summary>
    public static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "";
        }

        if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            value = "'" + value;
        }

        if (value.AsSpan().IndexOfAny(",\"\r\n") >= 0)
        {
            value = "\"" + value.Replace("\"", "\"\"") + "\"";
        }
        return value;
    }
}
