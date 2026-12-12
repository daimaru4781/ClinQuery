using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace ClinQuery.Api.Auth;

public static class AuthSetup
{
    /// <summary>操作がないまま、この時間が過ぎたらログアウトする（操作するたびに延びる）。</summary>
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(30);

    public static IServiceCollection AddClinQueryAuth(this IServiceCollection services)
    {
        services.AddScoped<UserRepository>();

        // パスワードは ASP.NET Core Identity のハッシュ方式（PBKDF2）で保存する。
        // Identity 全体（EF Core 前提）は使わず、ハッシュの部品だけを借りている。
        services.AddSingleton<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();

        services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = "clinquery.auth";
                options.Cookie.HttpOnly = true;                       // JavaScript から読めない
                options.Cookie.SameSite = SameSiteMode.Strict;        // ほかのサイトからのリクエストには付かない（CSRF 対策）
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // HTTPS で配信すれば Secure も付く
                options.ExpireTimeSpan = IdleTimeout;
                options.SlidingExpiration = true;

                options.Events = new CookieAuthenticationEvents
                {
                    // API なので、ログイン画面へのリダイレクトではなく 401 / 403 を返す
                    OnRedirectToLogin = context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return Task.CompletedTask;
                    },
                    OnRedirectToAccessDenied = context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        return Task.CompletedTask;
                    },
                    OnValidatePrincipal = ValidatePrincipalAsync,
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.SignedIn, policy => policy.RequireAuthenticatedUser())
            .AddPolicy(Policies.CanViewStats, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(Roles.Viewer, Roles.Extractor, Roles.Admin)
                .RequireAssertion(HasChangedInitialPassword))
            .AddPolicy(Policies.CanViewPatients, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(Roles.Extractor, Roles.Admin)
                .RequireAssertion(HasChangedInitialPassword))
            .AddPolicy(Policies.CanManageUsers, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(Roles.Admin)
                .RequireAssertion(HasChangedInitialPassword))
            .AddPolicy(Policies.CanViewAuditLogs, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(Roles.Admin)
                .RequireAssertion(HasChangedInitialPassword));

        return services;
    }

    // 仮のパスワードのままの人には、パスワード変更以外をさせない
    private static bool HasChangedInitialPassword(AuthorizationHandlerContext context) =>
        !context.User.HasClaim(AppClaims.MustChangePassword, "true");

    /// <summary>
    /// リクエストのたびに、Cookie の持ち主が今も有効か DB で確かめる。
    /// 無効化・権限変更・パスワード変更があれば SecurityStamp が変わっているので、その Cookie は使えなくなる。
    /// </summary>
    private static async Task ValidatePrincipalAsync(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        var idText = principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var stamp = principal?.FindFirst(AppClaims.SecurityStamp)?.Value;

        AppUser? user = null;
        if (long.TryParse(idText, out var id))
        {
            var users = context.HttpContext.RequestServices.GetRequiredService<UserRepository>();
            user = await users.FindByIdAsync(id, context.HttpContext.RequestAborted);
        }

        if (user is null || !user.IsActive || user.SecurityStamp != stamp)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }

    /// <summary>ログイン用の Cookie を発行する。</summary>
    public static Task SignInAsync(HttpContext http, AppUser user, string securityStamp, bool mustChangePassword)
    {
        Claim[] claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.UserName),
            new(ClaimTypes.Role, user.Role),
            new(AppClaims.DisplayName, user.DisplayName),
            new(AppClaims.SecurityStamp, securityStamp),
            new(AppClaims.MustChangePassword, mustChangePassword ? "true" : "false"),
        ];
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        // IsPersistent = false：ブラウザを閉じたらログアウトする
        return http.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false });
    }
}
