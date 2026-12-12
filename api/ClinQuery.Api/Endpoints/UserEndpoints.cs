using ClinQuery.Api.Audit;
using System.Security.Claims;
using ClinQuery.Api.Auth;
using Microsoft.AspNetCore.Identity;

namespace ClinQuery.Api.Endpoints;

public sealed record CreateUserRequest(string? UserName, string? DisplayName, string? Role, string? Password);
public sealed record UpdateUserRequest(string? DisplayName, string? Role, bool IsActive);
public sealed record ResetPasswordRequest(string? Password);

/// <summary>一覧に出す利用者の情報（パスワードのハッシュなどは返さない）。</summary>
public sealed record UserSummary(
    long Id,
    string UserName,
    string DisplayName,
    string Role,
    bool IsActive,
    bool MustChangePassword,
    DateTime? LockedUntil,
    DateTime? LastLoginAt,
    DateTime CreatedAt);

/// <summary>段階6：管理者による利用者の管理。</summary>
public static class UserEndpoints
{
    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var users = app.MapGroup("/api/users").RequireAuthorization(Policies.CanManageUsers);

        users.MapGet("", async (UserRepository repository, CancellationToken ct) =>
        {
            var now = DateTime.UtcNow;
            var list = await repository.ListAsync(ct);
            return Results.Ok(list.Select(u => ToSummary(u, now)));
        });

        // 新しい利用者には仮のパスワードを渡し、最初のログインで変えてもらう
        users.MapPost("", async (
            CreateUserRequest request,
            UserRepository repository,
            IPasswordHasher<AppUser> hasher,
            AuditLog audit,
            CancellationToken ct) =>
        {
            var userName = AccountRules.NormalizeUserName(request.UserName);
            var displayName = (request.DisplayName ?? "").Trim();
            var errors = new Dictionary<string, string[]>();

            if (AccountRules.ValidateUserName(userName) is { } userNameError)
                errors["userName"] = [userNameError];
            if (displayName.Length is 0 or > 50)
                errors["displayName"] = ["表示名は1〜50文字で入力してください。"];
            if (!Roles.IsValid(request.Role))
                errors["role"] = ["権限を選んでください。"];
            var passwordProblems = AccountRules.ValidatePassword(request.Password, userName);
            if (passwordProblems.Count > 0)
                errors["password"] = [.. passwordProblems];
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            var hash = hasher.HashPassword(new AppUser { UserName = userName }, request.Password!);
            var id = await repository.CreateAsync(userName, displayName, request.Role!, hash, mustChangePassword: true, ct);
            if (id is null)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["userName"] = [$"ユーザー名「{userName}」はすでに使われています。"],
                });
            }

            await audit.WriteAsync(AuditActions.UserCreate, new { target = userName, displayName, role = request.Role });
            var created = await repository.FindByIdAsync(id.Value, ct);
            return Results.Created($"/api/users/{id}", ToSummary(created!, DateTime.UtcNow));
        });

        users.MapPut("/{id:long}", async (
            long id,
            UpdateUserRequest request,
            ClaimsPrincipal principal,
            UserRepository repository,
            AuditLog audit,
            CancellationToken ct) =>
        {
            var user = await repository.FindByIdAsync(id, ct);
            if (user is null)
                return Results.NotFound();

            var displayName = (request.DisplayName ?? "").Trim();
            var errors = new Dictionary<string, string[]>();
            if (displayName.Length is 0 or > 50)
                errors["displayName"] = ["表示名は1〜50文字で入力してください。"];
            if (!Roles.IsValid(request.Role))
                errors["role"] = ["権限を選んでください。"];

            // 自分の権限を下げたり無効にしたりすると、管理者がいなくなることがあるので禁止する
            if (IsSelf(principal, id) && (request.Role != user.Role || !request.IsActive))
                errors["role"] = ["自分自身の権限の変更や無効化はできません。ほかの管理者に依頼してください。"];
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            await repository.UpdateAsync(id, displayName, request.Role!, request.IsActive, ct);

            // 何をどう変えたかを、変更前と変更後で記録する
            await audit.WriteAsync(AuditActions.UserUpdate, new
            {
                target = user.UserName,
                before = new { user.DisplayName, user.Role, user.IsActive },
                after = new { DisplayName = displayName, Role = request.Role, request.IsActive },
            });
            var updated = await repository.FindByIdAsync(id, ct);
            return Results.Ok(ToSummary(updated!, DateTime.UtcNow));
        });

        // パスワードを忘れた人のために、管理者が仮のパスワードを設定する（ロックも解除される）
        users.MapPost("/{id:long}/password", async (
            long id,
            ResetPasswordRequest request,
            UserRepository repository,
            IPasswordHasher<AppUser> hasher,
            AuditLog audit,
            CancellationToken ct) =>
        {
            var user = await repository.FindByIdAsync(id, ct);
            if (user is null)
                return Results.NotFound();

            var problems = AccountRules.ValidatePassword(request.Password, user.UserName);
            if (problems.Count > 0)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["password"] = [.. problems] });

            await repository.SetPasswordAsync(id, hasher.HashPassword(user, request.Password!), mustChangePassword: true, ct);
            await audit.WriteAsync(AuditActions.UserPasswordReset, new { target = user.UserName, via = "screen" });
            return Results.NoContent();
        });

        return app;
    }

    private static bool IsSelf(ClaimsPrincipal principal, long id) =>
        principal.FindFirst(ClaimTypes.NameIdentifier)?.Value == id.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static UserSummary ToSummary(AppUser u, DateTime now) => new(
        u.Id,
        u.UserName,
        u.DisplayName,
        u.Role,
        u.IsActive,
        u.MustChangePassword,
        AccountRules.IsLocked(u.LockedUntil, now) ? u.LockedUntil : null,
        u.LastLoginAt,
        u.CreatedAt);
}
