using ClinQuery.Api.Audit;
using System.Security.Claims;
using ClinQuery.Api.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;

namespace ClinQuery.Api.Endpoints;

public sealed record LoginRequest(string? UserName, string? Password);
public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);

/// <summary>ログイン中の人の情報（画面の出し分けに使う）。</summary>
public sealed record MeResponse(string UserName, string DisplayName, string Role, bool MustChangePassword);

/// <summary>段階6：ログイン・ログアウト・自分のパスワード変更。</summary>
public static class AuthEndpoints
{
    // ユーザー名が違うのか、パスワードが違うのかは教えない（存在するユーザー名を探られないように）
    private const string LoginFailedMessage = "ユーザー名またはパスワードが違います。";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/login", LoginAsync).AllowAnonymous();

        app.MapPost("/api/auth/logout", async (HttpContext http, AuditLog audit) =>
        {
            // Cookie を消す前に、誰がログアウトしたかを記録する
            if (http.User.Identity?.IsAuthenticated == true)
            {
                await audit.WriteAsync(AuditActions.Logout);
            }
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        }).AllowAnonymous();

        app.MapGet("/api/auth/me", (ClaimsPrincipal user) => Results.Ok(ToMe(user)))
            .RequireAuthorization(Policies.SignedIn);

        app.MapPost("/api/auth/password", ChangePasswordAsync)
            .RequireAuthorization(Policies.SignedIn);

        return app;
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        HttpContext http,
        UserRepository users,
        IPasswordHasher<AppUser> hasher,
        AuditLog audit,
        CancellationToken ct)
    {
        var userName = AccountRules.NormalizeUserName(request.UserName);
        var password = request.Password ?? "";

        // 失敗は、理由と、入力されたユーザー名を記録する（パスワードは記録しない）
        Task RecordFailureAsync(long? userId, string reason) => audit.WriteAsync(
            AuditActions.Login,
            new { reason },
            succeeded: false,
            actor: new AuditActor(userId, userName.Length > 64 ? userName[..64] : userName));

        var user = userName.Length > 0 ? await users.FindByUserNameAsync(userName, ct) : null;

        if (user is null || !user.IsActive)
        {
            // ユーザーがいないときも同じだけ時間をかけ、応答時間の差で見分けられないようにする
            hasher.HashPassword(new AppUser(), password);
            await RecordFailureAsync(user?.Id, user is null ? "unknown_user" : "inactive");
            return Unauthorized(LoginFailedMessage);
        }

        var now = DateTime.UtcNow;
        if (AccountRules.IsLocked(user.LockedUntil, now))
        {
            await RecordFailureAsync(user.Id, "locked");
            return Unauthorized($"パスワードを{AccountRules.MaxFailedLogins}回続けて間違えたため、しばらくログインできません。時間をおいてやり直すか、管理者に連絡してください。");
        }

        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (result == PasswordVerificationResult.Failed)
        {
            var (failedCount, lockedUntil) = AccountRules.AfterFailedLogin(user.FailedLoginCount, now);
            await users.RecordLoginFailureAsync(user.Id, failedCount, lockedUntil, ct);
            await RecordFailureAsync(user.Id, lockedUntil is null ? "wrong_password" : "wrong_password_now_locked");
            return Unauthorized(LoginFailedMessage);
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            await users.RehashAsync(user.Id, hasher.HashPassword(user, password), ct);
        }
        await users.RecordLoginSuccessAsync(user.Id, ct);
        await audit.WriteAsync(AuditActions.Login, actor: new AuditActor(user.Id, user.UserName));
        await AuthSetup.SignInAsync(http, user, user.SecurityStamp, user.MustChangePassword);

        return Results.Ok(new MeResponse(user.UserName, user.DisplayName, user.Role, user.MustChangePassword));
    }

    private static async Task<IResult> ChangePasswordAsync(
        ChangePasswordRequest request,
        ClaimsPrincipal principal,
        HttpContext http,
        UserRepository users,
        IPasswordHasher<AppUser> hasher,
        AuditLog audit,
        CancellationToken ct)
    {
        var id = long.Parse(principal.FindFirst(ClaimTypes.NameIdentifier)!.Value, System.Globalization.CultureInfo.InvariantCulture);
        var user = await users.FindByIdAsync(id, ct);
        if (user is null)
        {
            return Results.Unauthorized();
        }

        if (hasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword ?? "") == PasswordVerificationResult.Failed)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["currentPassword"] = ["今のパスワードが違います。"],
            });
        }

        var problems = AccountRules.ValidatePassword(request.NewPassword, user.UserName).ToList();
        if (request.NewPassword == request.CurrentPassword)
            problems.Add("今と同じパスワードは使えません。");
        if (problems.Count > 0)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["newPassword"] = [.. problems] });
        }

        var stamp = await users.SetPasswordAsync(user.Id, hasher.HashPassword(user, request.NewPassword!), mustChangePassword: false, ct);
        await audit.WriteAsync(AuditActions.PasswordChange);

        // ほかの端末のログインは無効になるが、今の画面はログインしたままにする
        await AuthSetup.SignInAsync(http, user, stamp, mustChangePassword: false);
        return Results.Ok(new MeResponse(user.UserName, user.DisplayName, user.Role, false));
    }

    private static MeResponse ToMe(ClaimsPrincipal user) => new(
        user.FindFirst(ClaimTypes.Name)?.Value ?? "",
        user.FindFirst(AppClaims.DisplayName)?.Value ?? "",
        user.FindFirst(ClaimTypes.Role)?.Value ?? "",
        user.HasClaim(AppClaims.MustChangePassword, "true"));

    private static IResult Unauthorized(string message) =>
        Results.Problem(title: message, statusCode: StatusCodes.Status401Unauthorized);
}
