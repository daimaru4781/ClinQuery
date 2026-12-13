using Dapper;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace ClinQuery.Api.Auth;

/// <summary>
/// 起動時に、利用者のテーブルを用意し、利用者が1人もいなければ最初の管理者を作る。
/// db/init の SQL は DB を作った最初の1回しか動かないので、あとから足すテーブルはここで作る。
/// </summary>
public static class AuthSchema
{
    private const string CreateTableSql = """
        CREATE TABLE IF NOT EXISTS app_users (
            id                    bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            user_name             text NOT NULL UNIQUE,
            display_name          text NOT NULL,
            role                  text NOT NULL CHECK (role IN ('viewer', 'extractor', 'admin')),
            password_hash         text NOT NULL,
            security_stamp        text NOT NULL,
            must_change_password  boolean NOT NULL DEFAULT false,
            is_active             boolean NOT NULL DEFAULT true,
            failed_login_count    integer NOT NULL DEFAULT 0,
            locked_until          timestamptz,
            last_login_at         timestamptz,
            created_at            timestamptz NOT NULL DEFAULT now(),
            updated_at            timestamptz NOT NULL DEFAULT now()
        );
        """;

    public static async Task EnsureAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
    {
        var dataSource = services.GetRequiredService<NpgsqlDataSource>();
        await using (var connection = await dataSource.OpenConnectionAsync())
        {
            await connection.ExecuteAsync(CreateTableSql);
        }

        using var scope = services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserRepository>();
        if (await users.CountAsync(CancellationToken.None) > 0)
        {
            return;
        }

        // 最初の管理者。パスワードを設定で渡さなければ、ランダムに作ってログに1回だけ出す。
        // どちらの場合も、最初のログインでパスワードの変更を求める。
        var userName = AccountRules.NormalizeUserName(configuration["InitialAdmin:UserName"] is { Length: > 0 } name ? name : "admin");
        var password = configuration["InitialAdmin:Password"];
        var generated = string.IsNullOrEmpty(password);
        if (generated)
        {
            password = AccountRules.GenerateTemporaryPassword();
        }

        var hasher = services.GetRequiredService<IPasswordHasher<AppUser>>();
        var hash = hasher.HashPassword(new AppUser { UserName = userName }, password!);
        await users.CreateAsync(userName, "管理者", Roles.Admin, hash, mustChangePassword: true, CancellationToken.None);

        if (generated)
        {
            logger.LogWarning(
                "最初の管理者を作成しました。ユーザー名: {UserName} / 仮パスワード: {Password}（最初のログインで変更してください。この表示は今回だけです）",
                userName, password);
        }
        else
        {
            logger.LogInformation("最初の管理者を作成しました。ユーザー名: {UserName}（設定したパスワードでログインし、変更してください）", userName);
        }
    }
}
