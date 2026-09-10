using System.Text;
using System.Text.Json;

namespace LowCodeApp.Server.Services
{
    /// <summary>
    /// プリザンター(Pleasanter)の認証を利用した CLB へのシングルサインオン設定。
    /// appsettings の "PleasanterSso" セクションから読む。秘密情報は含まない(内部URL等のみ)。
    /// </summary>
    public class PleasanterSsoSettings
    {
        /// <summary>連携を有効にするか。false のとき CLB は従来どおり自前ログイン画面を使う。</summary>
        public bool Enabled { get; set; }

        /// <summary>CLB サーバーからプリザンターへ問い合わせる内部URL(信頼できる固定値。ブラウザからは指定させない)。例: http://localhost:59802</summary>
        public string InternalBaseUrl { get; set; } = string.Empty;

        /// <summary>未認証時にブラウザを送るプリザンターのログインURL。例: http://localhost:59802/users/login</summary>
        public string LoginUrl { get; set; } = string.Empty;

        /// <summary>プリザンターへ転送する Cookie 名(前方一致。分割Cookie ...C1/C2 も拾う)。</summary>
        public string[] CookieNames { get; set; } = [".AspNetCore.Cookies", "Pleasanter_SessionGuid", ".AspNetCore.Session"];

        /// <summary>本人確認に使うプリザンターの拡張SQL名(POST /api/extended/sql の Name)。既定は SELECT @ipT/@ipU を返す ClbWhoAmI。</summary>
        public string ExtendedSqlName { get; set; } = "ClbWhoAmI";

        /// <summary>プリザンターで認証済みだが CLB のユーザーモジュールに対応する行が無いとき、プリザンターのログインIDで自動作成するか。
        /// false のときは未登録として拒否する(事前登録制)。</summary>
        public bool AutoProvisionUser { get; set; } = true;

        /// <summary>CLB セッションの再検証間隔(秒)。この時間を超えたら次回の保護操作でプリザンターに再問い合わせる。</summary>
        public int RevalidateSeconds { get; set; } = 60;

        /// <summary>プリザンターへの接続・応答タイムアウト(秒)。</summary>
        public int TimeoutSeconds { get; set; } = 5;
    }

    public enum SsoVerifyStatus
    {
        /// <summary>プリザンターで認証済み(パスワード+TOTP完了)。Identity 有効。</summary>
        Authenticated,
        /// <summary>プリザンター側で未認証(Cookie 無し・期限切れ・ログアウト・無効化等)。</summary>
        Unauthenticated,
        /// <summary>プリザンターに接続できない/応答が不正。成功扱いにしてはいけない。</summary>
        UpstreamError
    }

    public sealed class PleasanterIdentity
    {
        public int TenantId { get; init; }
        public int UserId { get; init; }
        public string LoginId { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
    }

    public readonly record struct SsoVerifyResult(SsoVerifyStatus Status, PleasanterIdentity? Identity)
    {
        public static readonly SsoVerifyResult Unauthenticated = new(SsoVerifyStatus.Unauthenticated, null);
        public static readonly SsoVerifyResult UpstreamError = new(SsoVerifyStatus.UpstreamError, null);
        public static SsoVerifyResult Ok(PleasanterIdentity id) => new(SsoVerifyStatus.Authenticated, id);
    }

    public interface IPleasanterSso
    {
        bool Enabled { get; }
        PleasanterSsoSettings Settings { get; }

        /// <summary>
        /// 受信リクエストが持つプリザンターの認証 Cookie を、サーバー間でプリザンターの whoami に転送して本人を検証する。
        /// ブラウザ由来の TenantId/UserId は一切信用せず、プリザンターがサーバー側で解決した値だけを返す。
        /// </summary>
        Task<SsoVerifyResult> VerifyAsync(HttpContext httpContext, CancellationToken ct);
    }

    public sealed class PleasanterSsoService : IPleasanterSso
    {
        public const string HttpClientName = "pleasanter-sso";

        readonly IHttpClientFactory _httpClientFactory;
        readonly ILogger<PleasanterSsoService> _logger;

        public PleasanterSsoService(IHttpClientFactory httpClientFactory, PleasanterSsoSettings settings, ILogger<PleasanterSsoService> logger)
        {
            _httpClientFactory = httpClientFactory;
            Settings = settings;
            _logger = logger;
        }

        public PleasanterSsoSettings Settings { get; }
        public bool Enabled => Settings.Enabled && !string.IsNullOrEmpty(Settings.InternalBaseUrl);

        public async Task<SsoVerifyResult> VerifyAsync(HttpContext httpContext, CancellationToken ct)
        {
            if (!Enabled) return SsoVerifyResult.Unauthenticated;

            var cookieHeader = BuildForwardCookieHeader(httpContext);
            //転送すべきプリザンターの Cookie が一つも無いなら、そもそも未ログイン。プリザンターへ問い合わせない。
            if (string.IsNullOrEmpty(cookieHeader)) return SsoVerifyResult.Unauthenticated;

            //プリザンターの拡張SQL API を、本人の Cookie を転送して呼ぶ。ApiKey は送らない(ブラウザセッションでの本人確認と混同しないため)、
            //Params で TenantId/UserId を渡さない(自己申告を排除)。プリザンターが SQL 実行直前に @ipT/@ipU を認証済み本人から自動注入する。
            var url = Settings.InternalBaseUrl.TrimEnd('/') + "/api/extended/sql";
            var requestBody = "{\"ApiVersion\":1.1,\"Name\":\"" + Settings.ExtendedSqlName + "\"}";
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(requestBody, Encoding.UTF8, "application/json")
                };
                //Cookie は要求単位でヘッダに直書きする。CookieContainer は使わない(利用者間の混同を防ぐ)。
                request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);

                var client = _httpClientFactory.CreateClient(HttpClientName);
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, Settings.TimeoutSeconds)));

                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);

                //リダイレクト(ログイン画面へ)や HTML は認証成功として扱わない。JSON の業務ステータスで判定する。
                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized) return SsoVerifyResult.Unauthenticated;
                if (!response.IsSuccessStatusCode) return SsoVerifyResult.UpstreamError;

                var mediaType = response.Content.Headers.ContentType?.MediaType ?? string.Empty;
                if (!mediaType.Contains("json", StringComparison.OrdinalIgnoreCase)) return SsoVerifyResult.UpstreamError;

                await using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cts.Token);
                var root = doc.RootElement;

                if (!TryGetInt(root, "StatusCode", out var statusCode)) return SsoVerifyResult.UpstreamError;
                if (statusCode == 401) return SsoVerifyResult.Unauthenticated;
                if (statusCode != 200) return SsoVerifyResult.UpstreamError;

                //拡張SQL の応答: { Response: { Data: { "<TableName>": [ { TenantId, UserId } ] } } }
                if (!root.TryGetProperty("Response", out var resp) || resp.ValueKind != JsonValueKind.Object)
                    return SsoVerifyResult.UpstreamError;
                if (!resp.TryGetProperty("Data", out var data) || data.ValueKind != JsonValueKind.Object)
                    return SsoVerifyResult.UpstreamError;
                //最初のテーブルの最初の行(テーブル名は問わない)
                JsonElement row = default; var found = false;
                foreach (var table in data.EnumerateObject())
                {
                    if (table.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var r in table.Value.EnumerateArray()) { row = r; found = true; break; }
                    }
                    if (found) break;
                }
                if (!found || row.ValueKind != JsonValueKind.Object) return SsoVerifyResult.UpstreamError;

                if (!TryGetInt(row, "TenantId", out var tenantId) || !TryGetInt(row, "UserId", out var userId))
                    return SsoVerifyResult.UpstreamError;
                //TenantId/UserId が 0 は本人未解決。認証成功にしない。
                if (userId <= 0) return SsoVerifyResult.Unauthenticated;

                return SsoVerifyResult.Ok(new PleasanterIdentity
                {
                    TenantId = tenantId,
                    UserId = userId,
                    LoginId = GetString(row, "LoginId"),
                    Name = GetString(row, "Name")
                });
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                _logger.LogWarning("Pleasanter SSO whoami timed out ({Url}).", url);
                return SsoVerifyResult.UpstreamError;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Pleasanter SSO whoami failed ({Url}).", url);
                return SsoVerifyResult.UpstreamError;
            }
        }

        //受信リクエストの Cookie から、設定した名前(前方一致=分割Cookie対応)に該当するものだけを Cookie ヘッダに組み立てる。
        //CLB 自身の Cookie(.CLB.Auth / X-ANTIFORGERY-TOKEN)は転送しない。
        string BuildForwardCookieHeader(HttpContext httpContext)
        {
            var sb = new StringBuilder();
            foreach (var (name, value) in httpContext.Request.Cookies)
            {
                var match = false;
                foreach (var prefix in Settings.CookieNames)
                {
                    if (!string.IsNullOrEmpty(prefix) && name.StartsWith(prefix, StringComparison.Ordinal)) { match = true; break; }
                }
                if (!match) continue;
                if (sb.Length > 0) sb.Append("; ");
                sb.Append(name).Append('=').Append(value);
            }
            return sb.ToString();
        }

        static bool TryGetInt(JsonElement obj, string name, out int value)
        {
            value = 0;
            if (!obj.TryGetProperty(name, out var el)) return false;
            if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out value)) return true;
            if (el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), out value)) return true;
            return false;
        }

        static string GetString(JsonElement obj, string name)
            => obj.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String ? el.GetString() ?? string.Empty : string.Empty;
    }
}
