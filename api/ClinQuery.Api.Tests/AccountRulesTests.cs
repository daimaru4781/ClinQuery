using ClinQuery.Api.Auth;

namespace ClinQuery.Api.Tests;

public class AccountRulesTests
{
    [Theory]
    [InlineData("  Admin ", "admin")]
    [InlineData("Yamada.Taro", "yamada.taro")]
    [InlineData(null, "")]
    public void ユーザー名は前後の空白を除いて小文字にそろえる(string? input, string expected)
    {
        Assert.Equal(expected, AccountRules.NormalizeUserName(input));
    }

    [Theory]
    [InlineData("admin", true)]
    [InlineData("yamada.taro", true)]
    [InlineData("user_01-a", true)]
    [InlineData("ab", false)]                // 短すぎる
    [InlineData("山田", false)]              // 全角
    [InlineData("taro yamada", false)]       // 空白
    [InlineData("a234567890123456789012345678901234", false)] // 長すぎる
    public void ユーザー名に使える文字と長さ(string userName, bool valid)
    {
        Assert.Equal(valid, AccountRules.ValidateUserName(userName) is null);
    }

    [Fact]
    public void 十分に長いパスワードなら問題なし()
    {
        Assert.Empty(AccountRules.ValidatePassword("correct-horse-battery", "yamada"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short-pass")]            // 12文字未満
    [InlineData("yamada-is-my-name")]     // ユーザー名を含む
    [InlineData("aaaaaaaaaaaaaaaa")]      // 同じ文字の繰り返し
    public void 弱いパスワードは受け付けない(string? password)
    {
        Assert.NotEmpty(AccountRules.ValidatePassword(password, "yamada"));
    }

    [Fact]
    public void 失敗が上限に届くまではロックしない()
    {
        var now = new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc);

        var (count, lockedUntil) = AccountRules.AfterFailedLogin(AccountRules.MaxFailedLogins - 2, now);

        Assert.Equal(AccountRules.MaxFailedLogins - 1, count);
        Assert.Null(lockedUntil);
    }

    [Fact]
    public void 失敗が上限に届いたら一定時間ロックする()
    {
        var now = new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc);

        var (count, lockedUntil) = AccountRules.AfterFailedLogin(AccountRules.MaxFailedLogins - 1, now);

        Assert.Equal(0, count);
        Assert.Equal(now + AccountRules.LockoutDuration, lockedUntil);
        Assert.True(AccountRules.IsLocked(lockedUntil, now.AddMinutes(1)));
        Assert.False(AccountRules.IsLocked(lockedUntil, now + AccountRules.LockoutDuration + TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public void ロックの期限がなければロックされていない()
    {
        Assert.False(AccountRules.IsLocked(null, DateTime.UtcNow));
    }
}

public class RolesTests
{
    [Theory]
    //          role         集計    患者一覧  ユーザー管理
    [InlineData("viewer",    true,  false,  false)]
    [InlineData("extractor", true,  true,   false)]
    [InlineData("admin",     true,  true,   true)]
    [InlineData("unknown",   false, false,  false)]
    [InlineData(null,        false, false,  false)]
    public void 役割ごとにできること(string? role, bool stats, bool patients, bool users)
    {
        Assert.Equal(stats, Roles.CanViewStats(role));
        Assert.Equal(patients, Roles.CanViewPatients(role));
        Assert.Equal(users, Roles.CanManageUsers(role));
    }
}
