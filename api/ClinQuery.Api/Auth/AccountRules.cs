using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace ClinQuery.Api.Auth;

/// <summary>ユーザー名・パスワード・ログイン失敗時のロックの決まりごと。DB を使わないのでテストしやすい。</summary>
public static partial class AccountRules
{
    public const int MinPasswordLength = 12;
    public const int MaxPasswordLength = 128;

    /// <summary>この回数続けてパスワードを間違えると、一定時間ログインできなくする。</summary>
    public const int MaxFailedLogins = 5;

    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    [GeneratedRegex("^[a-z0-9._-]{3,32}$")]
    private static partial Regex UserNamePattern();

    /// <summary>ユーザー名は小文字にそろえて保存・照合する（Admin と admin を同じ人として扱う）。</summary>
    public static string NormalizeUserName(string? userName) => (userName ?? "").Trim().ToLowerInvariant();

    public static string? ValidateUserName(string normalized) =>
        UserNamePattern().IsMatch(normalized)
            ? null
            : "ユーザー名は半角の英小文字・数字・「. _ -」で、3〜32文字にしてください。";

    /// <summary>パスワードの問題点を返す。問題がなければ空。</summary>
    public static IReadOnlyList<string> ValidatePassword(string? password, string userName)
    {
        var problems = new List<string>();
        if (string.IsNullOrEmpty(password))
        {
            problems.Add("パスワードを入力してください。");
            return problems;
        }
        if (password.Length < MinPasswordLength)
            problems.Add($"パスワードは {MinPasswordLength} 文字以上にしてください。");
        if (password.Length > MaxPasswordLength)
            problems.Add($"パスワードは {MaxPasswordLength} 文字以下にしてください。");
        if (userName.Length > 0 && password.Contains(userName, StringComparison.OrdinalIgnoreCase))
            problems.Add("パスワードにユーザー名を含めないでください。");
        if (password.Distinct().Count() < 4)
            problems.Add("同じ文字の繰り返しが多すぎます。");
        return problems;
    }

    // 読み間違えやすい文字（0/O, 1/l/I）を除いた文字
    private const string TemporaryPasswordChars = "abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    /// <summary>仮パスワード（16文字・暗号論的に安全な乱数）。</summary>
    public static string GenerateTemporaryPassword() =>
        RandomNumberGenerator.GetString(TemporaryPasswordChars, 16);

    /// <summary>ロック中かどうか。時刻はすべて UTC。</summary>
    public static bool IsLocked(DateTime? lockedUntil, DateTime now) => lockedUntil is { } until && until > now;

    /// <summary>パスワードを間違えたあとの、失敗回数とロックの期限。</summary>
    public static (int FailedCount, DateTime? LockedUntil) AfterFailedLogin(int failedCount, DateTime now)
    {
        var next = failedCount + 1;
        return next >= MaxFailedLogins
            ? (0, now + LockoutDuration)   // ロックしたら数え直す（ロックが明けたらまた5回まで）
            : (next, null);
    }
}
