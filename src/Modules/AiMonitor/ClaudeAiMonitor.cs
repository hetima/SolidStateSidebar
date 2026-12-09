using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using SSS.Core;

namespace SSS.Module.AiMonitor
{
    public class ClaudeAiMonitor : AiMonitor
    {
        private static readonly string CredentialsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".claude", ".credentials.json");

        private const string UsageEndpoint = "https://api.anthropic.com/api/oauth/usage";
        private const string TokenUrl = "https://platform.claude.com/v1/oauth/token";
        private const string ClientId = "9d1c250a-e61b-44d9-88ed-5944d1962f5e";
        private const string BetaHeader = "oauth-2025-04-20";

        private static readonly SemaphoreSlim _lock = new(1, 1);

        public ClaudeAiMonitor(string name) : base("claude", name, "claude.svg")
        {
            Metrics =
            [
                new UsageMetric(MetricKey.Claude5h, "5h"),
                new UsageMetric(MetricKey.Claude1w, "1w"),
            ];
        }

        protected override async Task RefreshAsync(ResetTimeDisplay shortDisplay, ResetTimeDisplay longDisplay)
        {
            var token = await GetValidAccessTokenAsync();
            if (string.IsNullOrEmpty(token)) { SetAll("Error"); return; }

            var request = new HttpRequestMessage(HttpMethod.Get, UsageEndpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Add("anthropic-beta", BetaHeader);

            var response = await Http.SendAsync(request);
            if (!response.IsSuccessStatusCode) { SetAll("Error"); return; }

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            Metric(0).SetText(FormatWindow(root, "five_hour", isWeekly: false, shortDisplay));
            Metric(1).SetText(FormatWindow(root, "seven_day", isWeekly: true,  longDisplay));
        }

        /// <summary>utilization と resets_at を整形する。</summary>
        private static string FormatWindow(JsonElement root, string key, bool isWeekly, ResetTimeDisplay display)
        {
            if (!root.TryGetProperty(key, out var win) || win.ValueKind == JsonValueKind.Null)
                return "-";

            double util = win.TryGetProperty("utilization", out var u) ? u.GetDouble() : 0;
            DateTime? resetAt = win.TryGetProperty("resets_at", out var ra) &&
                                DateTimeOffset.TryParse(ra.GetString(), out var dt)
                ? dt.LocalDateTime : null;

            return FormatUsage(util, resetAt, isWeekly, display);
        }

        /// <summary>
        /// 有効なアクセストークンを返す。期限切れなら自動リフレッシュする。
        /// </summary>
        private static async Task<string?> GetValidAccessTokenAsync()
        {
            await _lock.WaitAsync();
            try
            {
                if (!File.Exists(CredentialsPath)) return null;

                string raw;
                string? accessToken, refreshToken;
                long expiresAt;
                try
                {
                    raw = File.ReadAllText(CredentialsPath);
                    using var doc = JsonDocument.Parse(raw);
                    var oauthEl = doc.RootElement.GetProperty("claudeAiOauth");
                    accessToken  = oauthEl.TryGetProperty("accessToken",  out var at) ? at.GetString() : null;
                    refreshToken = oauthEl.TryGetProperty("refreshToken", out var rt) ? rt.GetString() : null;
                    expiresAt    = oauthEl.TryGetProperty("expiresAt",    out var ea) ? ea.GetInt64()  : 0;
                }
                catch (Exception ex) { Debug.WriteLine(ex); return null; }

                if (accessToken is null) return null;

                // 60秒バッファ付きで有効期限チェック
                if (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() < expiresAt - 60_000)
                    return accessToken;

                // リフレッシュ試行
                var newToken = await TryRefreshAsync(refreshToken);
                if (newToken is null) return accessToken;

                // credentials.json に書き戻す（既存フィールドを保持）
                try
                {
                    var rawNode = JsonNode.Parse(File.ReadAllText(CredentialsPath))!;
                    rawNode["claudeAiOauth"]!["accessToken"] = newToken.AccessToken;
                    rawNode["claudeAiOauth"]!["expiresAt"]   = newToken.ExpiresAt;
                    if (!string.IsNullOrEmpty(newToken.RefreshToken))
                        rawNode["claudeAiOauth"]!["refreshToken"] = newToken.RefreshToken;
                    File.WriteAllText(CredentialsPath,
                        rawNode.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                }
                catch (Exception ex) { Debug.WriteLine(ex); /* 書き込み失敗は無視 */ }

                return newToken.AccessToken;
            }
            finally
            {
                _lock.Release();
            }
        }

        private static async Task<RefreshResult?> TryRefreshAsync(string? refreshToken)
        {
            if (string.IsNullOrEmpty(refreshToken)) return null;
            try
            {
                var body = JsonSerializer.Serialize(new
                {
                    grant_type    = "refresh_token",
                    refresh_token = refreshToken,
                    client_id     = ClientId
                });
                var response = await Http.SendAsync(new HttpRequestMessage(HttpMethod.Post, TokenUrl)
                {
                    Content = new StringContent(body, Encoding.UTF8, "application/json")
                });
                if (!response.IsSuccessStatusCode) return null;

                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                var root = doc.RootElement;
                if (!root.TryGetProperty("access_token", out var at)) return null;

                long expiresAt = root.TryGetProperty("expires_in", out var ei)
                    ? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + ei.GetInt64() * 1000
                    : DateTimeOffset.UtcNow.AddHours(5).ToUnixTimeMilliseconds();

                string? newRefresh = root.TryGetProperty("refresh_token", out var rt) ? rt.GetString() : null;
                return new RefreshResult(at.GetString()!, expiresAt, newRefresh);
            }
            catch (Exception ex) { Debug.WriteLine(ex); return null; }
        }

        /// <summary>保存済みのアクセストークンがあるか（期限は問わない。更新時に再取得する）</summary>
        public static bool IsAvailable()
        {
            try
            {
                if (!File.Exists(CredentialsPath)) return false;
                using var doc = JsonDocument.Parse(File.ReadAllText(CredentialsPath));
                return doc.RootElement.TryGetProperty("claudeAiOauth", out var oauth) &&
                       oauth.TryGetProperty("accessToken", out var token) &&
                       !string.IsNullOrEmpty(token.GetString());
            }
            catch (Exception ex) { Debug.WriteLine(ex); return false; }
        }

        private record RefreshResult(string AccessToken, long ExpiresAt, string? RefreshToken);
    }
}
