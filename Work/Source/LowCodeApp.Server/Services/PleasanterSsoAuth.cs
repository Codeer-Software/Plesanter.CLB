using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace LowCodeApp.Server.Services
{
    /// <summary>
    /// プリザンターで検証済みの本人を CLB の認証 Cookie に落とし込むヘルパ。
    /// CLB 側のユーザー識別子(NameIdentifier)は "TenantId:UserId"。表示名は Name(無ければ LoginId)。
    /// 併せて再検証用に検証時刻(unix秒)と、突き合わせ用の TenantId/UserId を claim に持つ。
    /// </summary>
    public static class PleasanterSsoAuth
    {
        public const string ClaimTenant = "pleasanter_tenant";
        public const string ClaimUser = "pleasanter_user";
        public const string ClaimVerifiedAt = "sso_verified_at";

        //NameIdentifier は CLB のユーザーモジュール(AppUser)の Id(整数)。ローコード基盤が現在ユーザーの解決に使うため、
        //プリザンターの TenantId/UserId をそのまま入れてはいけない(整数として解釈され失敗する)。
        //突き合わせ用に、別 claim でプリザンターの TenantId/UserId を保持する。
        public static ClaimsPrincipal BuildPrincipal(string clbUserId, string displayName, int tenantId, int userId, long verifiedAtUnix)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.Name, displayName ?? string.Empty),
                new(ClaimTypes.NameIdentifier, clbUserId),
                new(ClaimTenant, tenantId.ToString()),
                new(ClaimUser, userId.ToString()),
                new(ClaimVerifiedAt, verifiedAtUnix.ToString())
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            return new ClaimsPrincipal(identity);
        }

        //CLB 側 Cookie を発行する。プリザンター側の期限に合わせて延長しすぎないよう IsPersistent=false(セッションCookie)。
        public static Task SignInAsync(HttpContext ctx, string clbUserId, string displayName, int tenantId, int userId)
        {
            var principal = BuildPrincipal(clbUserId, displayName, tenantId, userId, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            return ctx.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties { IsPersistent = false });
        }

        //再検証成功時: 既存の CLB ユーザー id / 表示名を保ったまま検証時刻だけ更新する(本人は同じ)。
        public static Task RefreshAsync(HttpContext ctx, PleasanterIdentity id)
        {
            var clbUserId = ctx.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty;
            var displayName = ctx.User.FindFirst(ClaimTypes.Name)?.Value ?? string.Empty;
            return SignInAsync(ctx, clbUserId, displayName, id.TenantId, id.UserId);
        }

        public static Task SignOutAsync(HttpContext ctx)
            => ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        /// <summary>検証時刻からの経過秒。claim が無ければ十分大きい値(=要再検証)。</summary>
        public static long VerifiedAtAgeSeconds(ClaimsPrincipal user)
        {
            var raw = user.FindFirst(ClaimVerifiedAt)?.Value;
            if (!long.TryParse(raw, out var at)) return long.MaxValue;
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds() - at;
        }

        public static bool Matches(PleasanterIdentity id, ClaimsPrincipal user)
            => user.FindFirst(ClaimUser)?.Value == id.UserId.ToString()
            && user.FindFirst(ClaimTenant)?.Value == id.TenantId.ToString();

        public static bool IsSsoPrincipal(ClaimsPrincipal user)
            => user.FindFirst(ClaimUser) != null;
    }

    /// <summary>
    /// SSO セッションの再検証ミドルウェア。保護対象の API(/api/*、ただし /api/account/* を除く)に対し、
    /// CLB Cookie の検証時刻が RevalidateSeconds を超えていたらプリザンターへ再問い合わせする。
    /// 上流で未認証/不一致/接続不可(=成功と確認できない)なら CLB もサインアウトして 401 を返す(保護操作を拒否)。
    /// 画面(UI)ではなくサーバー側の入口で失効を反映する。
    /// </summary>
    public sealed class PleasanterSsoRevalidationMiddleware
    {
        readonly RequestDelegate _next;

        public PleasanterSsoRevalidationMiddleware(RequestDelegate next) => _next = next;

        public async Task Invoke(HttpContext ctx, IPleasanterSso sso)
        {
            if (sso.Enabled
                && ShouldGuard(ctx.Request.Path)
                && ctx.User?.Identity?.IsAuthenticated == true
                && PleasanterSsoAuth.IsSsoPrincipal(ctx.User))
            {
                if (PleasanterSsoAuth.VerifiedAtAgeSeconds(ctx.User) > sso.Settings.RevalidateSeconds)
                {
                    var result = await sso.VerifyAsync(ctx, ctx.RequestAborted);
                    if (result.Status != SsoVerifyStatus.Authenticated
                        || result.Identity is null
                        || !PleasanterSsoAuth.Matches(result.Identity, ctx.User))
                    {
                        //既知の失効を古いセッションで上書きしない。上流エラーでも延長しない。
                        await PleasanterSsoAuth.SignOutAsync(ctx);
                        ctx.Response.StatusCode = result.Status == SsoVerifyStatus.UpstreamError
                            ? StatusCodes.Status503ServiceUnavailable
                            : StatusCodes.Status401Unauthorized;
                        return;
                    }
                    //有効を再確認できたので検証時刻を更新(Cookie 再発行)。CLB ユーザー id は保持。
                    await PleasanterSsoAuth.RefreshAsync(ctx, result.Identity);
                }
            }
            await _next(ctx);
        }

        static bool ShouldGuard(PathString path)
            => path.StartsWithSegments("/api")
            && !path.StartsWithSegments("/api/account");
    }
}
