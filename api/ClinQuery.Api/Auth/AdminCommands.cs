using ClinQuery.Api.Audit;
using Microsoft.AspNetCore.Identity;

namespace ClinQuery.Api.Auth;

/// <summary>
/// サーバー上で実行する管理用コマンド。画面にログインできないとき（管理者がパスワードを忘れたなど）の最後の手段。
/// サーバーに入ってコマンドを打てる人だけが使えるので、画面の「パスワードを忘れた」機能より安全。
///
///   docker compose exec api dotnet ClinQuery.Api.dll reset-password admin
/// </summary>
public static class AdminCommands
{
    public const string ResetPassword = "reset-password";

    /// <summary>引数が管理用コマンドかどうか（そうなら Web サーバーは起動しない）。</summary>
    public static bool IsCommand(string[] args) => args.Length > 0 && args[0] == ResetPassword;

    /// <summary>コマンドを実行し、終了コードを返す。</summary>
    public static async Task<int> RunAsync(string[] args, IServiceProvider services)
    {
        if (args is not [ResetPassword, var userNameArg])
        {
            Console.Error.WriteLine("使い方: dotnet ClinQuery.Api.dll reset-password <ユーザー名>");
            return 2;
        }

        using var scope = services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserRepository>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();
        var audit = scope.ServiceProvider.GetRequiredService<AuditLog>();

        var userName = AccountRules.NormalizeUserName(userNameArg);
        var user = await users.FindByUserNameAsync(userName, CancellationToken.None);
        if (user is null)
        {
            Console.Error.WriteLine($"ユーザー「{userName}」は見つかりません。");
            return 1;
        }

        // 仮パスワードにして、ロックを解除し、ログイン中の Cookie を無効にする
        var password = AccountRules.GenerateTemporaryPassword();
        await users.SetPasswordAsync(user.Id, hasher.HashPassword(user, password), mustChangePassword: true, CancellationToken.None);
        await audit.WriteAsync(
            AuditActions.UserPasswordReset,
            new { target = user.UserName, via = "command" },
            actor: new AuditActor(null, AuditLog.CommandLineActor));

        Console.WriteLine($"ユーザー「{user.UserName}」（{user.DisplayName}）のパスワードを再設定しました。");
        Console.WriteLine($"仮パスワード: {password}");
        Console.WriteLine("この仮パスワードでログインすると、新しいパスワードへの変更を求められます。ロックも解除しました。");
        if (!user.IsActive)
        {
            Console.WriteLine("注意: このユーザーは「無効」になっているため、このままではログインできません。ほかの管理者に有効にしてもらってください。");
        }
        return 0;
    }
}
