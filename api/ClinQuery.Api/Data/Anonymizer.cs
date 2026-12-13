using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ClinQuery.Api.Models;

namespace ClinQuery.Api.Data;

/// <summary>
/// CSV に出す前の匿名化。DB を使わないのでテストしやすい。
///
/// 考え方は国立情報学研究所「匿名加工情報の適正な加工の方法に関する報告書」（2017）を参考にしている。
///   - 患者ID は、鍵付きハッシュ（HMAC-SHA256）による仮ID か、行を並べ替えてから振る連番に置き換える
///   - 仮ID は提供先ごとに別の鍵を使い、別々の提供先に渡したデータを突き合わせられないようにする
///   - 元の並び順から情報が漏れないよう、仮ID なら仮ID の順に、連番なら並べ替えてから出力する
///   - 生年月日などの日付や年齢を粗くし、同じ属性の人が少ない行は除く（k-匿名性）
///
/// ただし、これで法令上の「匿名加工情報」の基準を満たすかは、データ全体と使い方で判断が必要。
/// </summary>
public static class Anonymizer
{
    /// <summary>仮ID の元になる秘密の鍵の最低の長さ（文字数）。</summary>
    public const int MinSecretLength = 32;

    /// <summary>年齢を区分にするとき、この年齢以上はまとめる（高齢の人は少なく、特定されやすいため）。</summary>
    public const int AgeTopCode = 90;

    /// <summary>日付の列（精度を落とす対象）。</summary>
    private static readonly string[] DateColumns = ["birthDate", "deathDate", "lastEncounterAt"];

    /// <summary>
    /// 組み合わせると個人を特定しやすい属性（準識別子）。少人数の除外は、出力する列のうちこれらの組み合わせで数える。
    /// 病名数や最終受診日も手がかりになりうるが、ここでは人口統計的な属性に限っている。
    /// </summary>
    public static readonly IReadOnlyList<string> QuasiIdentifierColumns = ["gender", "birthDate", "age", "deathDate"];

    public sealed record Result(IReadOnlyList<IReadOnlyDictionary<string, string?>> Rows, int RemovedCount);

    /// <param name="rows">PatientCsv.ToValues で作った行</param>
    /// <param name="columns">出力する列</param>
    /// <param name="options">匿名化の設定（null なら何もしない）</param>
    /// <param name="secret">仮ID の秘密の鍵（仮ID のときだけ必要）</param>
    /// <param name="random">連番のときの並べ替えに使う乱数（テストでは固定する）</param>
    public static Result Apply(
        IEnumerable<Dictionary<string, string?>> rows,
        IReadOnlyCollection<string> columns,
        ExportAnonymization? options,
        string? secret,
        Random? random = null)
    {
        var list = rows.Select(r => new Dictionary<string, string?>(r)).ToList();
        if (options is null)
        {
            return new Result(list, 0);
        }

        // 1. 日付と年齢を粗くする
        foreach (var row in list)
        {
            foreach (var key in DateColumns)
            {
                row[key] = TruncateDate(row.GetValueOrDefault(key), options.DatePrecision);
            }
            row["age"] = GroupAge(row.GetValueOrDefault("age"), options.AgeGrouping);
        }

        // 2. 同じ属性の組み合わせの人が k 人未満の行を除く
        var removed = 0;
        if (options.MinGroupSize is int k and > 1)
        {
            var quasi = QuasiIdentifierColumns.Where(c => columns.Contains(c)).ToArray();
            if (quasi.Length > 0)
            {
                var groupSizes = list
                    .GroupBy(r => GroupKey(r, quasi))
                    .ToDictionary(g => g.Key, g => g.Count());
                removed = list.RemoveAll(r => groupSizes[GroupKey(r, quasi)] < k);
            }
        }

        // 3. 患者ID を置き換え、並び順を元のデータと無関係にする
        switch (options.IdMode)
        {
            case IdMode.Sequential:
                var shuffled = list.ToArray();
                (random ?? Random.Shared).Shuffle(shuffled);
                for (var i = 0; i < shuffled.Length; i++)
                {
                    shuffled[i]["id"] = $"P{i + 1:D6}";
                }
                list = [.. shuffled];
                break;

            case IdMode.Pseudonym:
                var key = DeriveRecipientKey(secret!, options.Recipient!);
                foreach (var row in list)
                {
                    row["id"] = Pseudonym(key, row.GetValueOrDefault("id") ?? "");
                }
                list = [.. list.OrderBy(r => r["id"], StringComparer.Ordinal)];
                break;
        }

        return new Result(list, removed);
    }

    /// <summary>"2024-07-30" を、精度に応じて "2024-07" や "2024" にする。</summary>
    public static string? TruncateDate(string? date, DatePrecision precision) =>
        date is null || date.Length < 10
            ? date
            : precision switch
            {
                DatePrecision.Month => date[..7],
                DatePrecision.Year => date[..4],
                _ => date,
            };

    /// <summary>年齢を "40-44" や "40-49" の区分にする。区分にするときは 90歳以上を "90+" にまとめる。</summary>
    public static string? GroupAge(string? age, AgeGrouping grouping)
    {
        if (grouping == AgeGrouping.Exact || !int.TryParse(age, NumberStyles.None, CultureInfo.InvariantCulture, out var years))
        {
            return age;
        }
        if (years >= AgeTopCode)
        {
            return $"{AgeTopCode}+";
        }
        var width = grouping == AgeGrouping.FiveYears ? 5 : 10;
        var from = years / width * width;
        return $"{from}-{from + width - 1}";
    }

    /// <summary>提供先の名前の表記ゆれ（全角・半角、前後の空白、大文字・小文字）をそろえる。</summary>
    public static string NormalizeRecipient(string recipient) =>
        recipient.Normalize(NormalizationForm.FormKC).Trim().ToLowerInvariant();

    /// <summary>秘密の鍵と提供先の名前から、その提供先専用の鍵を作る。</summary>
    public static byte[] DeriveRecipientKey(string secret, string recipient) =>
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes("clinquery:recipient:" + NormalizeRecipient(recipient)));

    /// <summary>仮ID。同じ患者・同じ提供先なら毎回同じ値になる（その提供先は複数回の出力を突き合わせられる）。</summary>
    public static string Pseudonym(byte[] recipientKey, string patientId) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(recipientKey, Encoding.UTF8.GetBytes(patientId)))[..20];

    private static string GroupKey(IReadOnlyDictionary<string, string?> row, string[] keys) =>
        string.Join('\u001f', keys.Select(k => row.GetValueOrDefault(k) ?? ""));
}
