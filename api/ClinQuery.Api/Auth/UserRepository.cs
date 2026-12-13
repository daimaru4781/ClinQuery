using Dapper;
using Npgsql;

namespace ClinQuery.Api.Auth;

/// <summary>アプリの利用者（患者ではない）。</summary>
public sealed class AppUser
{
    public long Id { get; set; }
    public string UserName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Role { get; set; } = "";
    public string PasswordHash { get; set; } = "";

    /// <summary>権限・有効/無効・パスワードを変えるたびに作り直す値。ログイン中の Cookie と違えば、その Cookie は無効にする。</summary>
    public string SecurityStamp { get; set; } = "";

    public bool MustChangePassword { get; set; }
    public bool IsActive { get; set; }
    public int FailedLoginCount { get; set; }
    public DateTime? LockedUntil { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class UserRepository(NpgsqlDataSource dataSource)
{
    private const string Columns = """
        id, user_name, display_name, role, password_hash, security_stamp,
        must_change_password, is_active, failed_login_count, locked_until, last_login_at, created_at
        """;

    public static string NewSecurityStamp() => Guid.NewGuid().ToString("N");

    public async Task<AppUser?> FindByIdAsync(long id, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<AppUser>(new CommandDefinition(
            $"SELECT {Columns} FROM app_users WHERE id = @id", new { id }, cancellationToken: ct));
    }

    public async Task<AppUser?> FindByUserNameAsync(string userName, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<AppUser>(new CommandDefinition(
            $"SELECT {Columns} FROM app_users WHERE user_name = @userName", new { userName }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<AppUser>> ListAsync(CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<AppUser>(new CommandDefinition(
            $"SELECT {Columns} FROM app_users ORDER BY user_name", cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<long> CountAsync(CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM app_users", cancellationToken: ct));
    }

    /// <summary>作成できたら id を返す。同じユーザー名がすでにあれば null。</summary>
    public async Task<long?> CreateAsync(
        string userName, string displayName, string role, string passwordHash, bool mustChangePassword, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<long?>(new CommandDefinition("""
            INSERT INTO app_users (user_name, display_name, role, password_hash, security_stamp, must_change_password)
            VALUES (@userName, @displayName, @role, @passwordHash, @stamp, @mustChangePassword)
            ON CONFLICT (user_name) DO NOTHING
            RETURNING id
            """,
            new { userName, displayName, role, passwordHash, stamp = NewSecurityStamp(), mustChangePassword },
            cancellationToken: ct));
    }

    /// <summary>表示名・権限・有効/無効を変える。権限か有効/無効が変わったら、その人のログイン中の Cookie を無効にする。</summary>
    public async Task UpdateAsync(long id, string displayName, string role, bool isActive, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE app_users SET
              display_name = @displayName,
              security_stamp = CASE WHEN role <> @role OR is_active <> @isActive THEN @stamp ELSE security_stamp END,
              role = @role,
              is_active = @isActive,
              updated_at = now()
            WHERE id = @id
            """,
            new { id, displayName, role, isActive, stamp = NewSecurityStamp() },
            cancellationToken: ct));
    }

    /// <summary>パスワードを変える。ロックも解除し、ほかの端末のログインは無効にする。新しい SecurityStamp を返す。</summary>
    public async Task<string> SetPasswordAsync(long id, string passwordHash, bool mustChangePassword, CancellationToken ct)
    {
        var stamp = NewSecurityStamp();
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE app_users SET
              password_hash = @passwordHash,
              must_change_password = @mustChangePassword,
              security_stamp = @stamp,
              failed_login_count = 0,
              locked_until = NULL,
              updated_at = now()
            WHERE id = @id
            """,
            new { id, passwordHash, mustChangePassword, stamp },
            cancellationToken: ct));
        return stamp;
    }

    /// <summary>ハッシュの方式が新しくなったときに、ログイン成功のついでに作り直す（Cookie は無効にしない）。</summary>
    public async Task RehashAsync(long id, string passwordHash, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE app_users SET password_hash = @passwordHash WHERE id = @id",
            new { id, passwordHash }, cancellationToken: ct));
    }

    public async Task RecordLoginSuccessAsync(long id, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE app_users SET failed_login_count = 0, locked_until = NULL, last_login_at = now()
            WHERE id = @id
            """, new { id }, cancellationToken: ct));
    }

    public async Task RecordLoginFailureAsync(long id, int failedCount, DateTime? lockedUntil, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE app_users SET failed_login_count = @failedCount, locked_until = @lockedUntil WHERE id = @id",
            new { id, failedCount, lockedUntil }, cancellationToken: ct));
    }
}
