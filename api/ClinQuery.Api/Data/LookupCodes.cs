namespace ClinQuery.Api.Data;

/// <summary>一覧 API の codes（カンマ区切りのコード）の読み取り。DB を使わないのでテストしやすい。</summary>
public static class LookupCodes
{
    public const int MaxCodes = 50;
    public const int MaxCodeLength = 64;

    /// <summary>
    /// カンマで分け、前後の空白を除き、空のものと重複を除く。問題があれば Error にメッセージを入れる。
    /// </summary>
    /// <param name="codes">カンマ区切りのコード</param>
    /// <param name="list">コードの配列</param>
    /// <param name="error">問題があればエラーメッセージ
    /// <returns>コードの配列。問題があればエラーメッセージを返す。</returns>
    public static bool TryParse(string codes, out string[] list, out string? error)
    {
        list = codes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Distinct()
                    .ToArray();
        error = list.Length == 0 ? "codes にコードが入っていません。"
              : list.Length > MaxCodes ? $"codes は{MaxCodes}個までです。"
              : list.Any(c => c.Length > MaxCodeLength) ? "コードが長すぎます。"
              : null;
        return error is null;
    }
}