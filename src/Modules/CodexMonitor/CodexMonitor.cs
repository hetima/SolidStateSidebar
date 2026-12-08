using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading.Tasks;
using SSS.Core;
using SSS.Module.UsageMonitor;

namespace SSS.Module.CodexMonitor
{
    public class CodexMonitor : UsageMonitorBase
    {
        private static readonly string AuthPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".codex", "auth.json");

        private const string UsageEndpoint = "https://chatgpt.com/backend-api/wham/usage";
        private const string CreditsEndpoint = "https://chatgpt.com/backend-api/wham/rate-limit-reset-credits";

        public CodexMonitor(bool showResetCredits) : base("codex", "Codex", "codex.svg")
        {
            var metrics = new System.Collections.Generic.List<iMetric>
            {
                new UsageMetric(MetricKey.Codex5h, "5h"),
                new UsageMetric(MetricKey.Codex1w, "1w"),
            };
            if (showResetCredits)
                metrics.Add(new UsageMetric(MetricKey.CodexCredits, "-"));

            Metrics = [.. metrics];
        }

        protected override async Task RefreshAsync(ResetTimeDisplay shortDisplay, ResetTimeDisplay longDisplay)
        {
            var token = TryGetAccessToken();
            if (string.IsNullOrEmpty(token)) { SetAll("Error"); return; }

            var request = new HttpRequestMessage(HttpMethod.Get, UsageEndpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await Http.SendAsync(request);
            if (!response.IsSuccessStatusCode) { SetAll("Error"); return; }

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (!root.TryGetProperty("rate_limit", out var rl)) { SetAll("Error"); return; }

            Metric(0).SetText(FormatWindow(rl, "primary_window",   isWeekly: false, shortDisplay));
            Metric(1).SetText(FormatWindow(rl, "secondary_window", isWeekly: true,  longDisplay));

            if (Metrics!.Length >= 3)
                await RefreshResetCreditsAsync(token, Metric(2));
        }

        /// <summary>
        /// used_percent と reset_at を整形する。例: "45% (2h30m)" / "45% (6d)"
        /// </summary>
        private static string FormatWindow(JsonElement rl, string key, bool isWeekly, ResetTimeDisplay display)
        {
            if (!rl.TryGetProperty(key, out var win) || win.ValueKind == JsonValueKind.Null)
                return "-";

            double pct = win.TryGetProperty("used_percent", out var u) ? u.GetDouble() : 0;

            // 5h枠が未使用の場合も1% 5時間後の時刻が返ってくるので別のプロパティを調べる
            if (!isWeekly &&
                win.TryGetProperty("limit_window_seconds", out var lws) &&
                win.TryGetProperty("reset_after_seconds", out var ras) &&
                lws.TryGetInt64(out var lwsVal) && ras.TryGetInt64(out var rasVal) &&
                lwsVal == rasVal)
            {
                return $"{0}%";
            }

            DateTime? resetAt = win.TryGetProperty("reset_at", out var ra) && ra.TryGetInt64(out var epoch)
                ? DateTimeOffset.FromUnixTimeSeconds(epoch).LocalDateTime : null;

            return FormatUsage(pct, resetAt, isWeekly, display);
        }

        /// <summary>
        /// rate-limit-reset-credits API を叩き、available な codex_rate_limits クレジットの件数と
        /// 直近の expires_at をメトリクスに反映する。
        /// </summary>
        private static async Task RefreshResetCreditsAsync(string token, UsageMetric metric)
        {
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, CreditsEndpoint);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                var response = await Http.SendAsync(request);
                if (!response.IsSuccessStatusCode) { metric.SetLabel("-"); metric.SetText("Error"); return; }

                var json = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                if (!root.TryGetProperty("credits", out var credits)) { metric.SetLabel("-"); metric.SetText("-"); return; }

                // status:available かつ reset_type:codex_rate_limits のものを抽出
                DateTimeOffset? nearest = null;
                int count = 0;
                foreach (var c in credits.EnumerateArray())
                {
                    if (c.TryGetProperty("status", out var s) && s.GetString() != "available") continue;
                    if (c.TryGetProperty("reset_type", out var r) && r.GetString() != "codex_rate_limits") continue;

                    count++;
                    if (c.TryGetProperty("expires_at", out var exp) && exp.ValueKind == JsonValueKind.String)
                    {
                        if (DateTimeOffset.TryParse(exp.GetString(), out var dto))
                        {
                            if (nearest == null || dto < nearest)
                                nearest = dto;
                        }
                    }
                }

                metric.SetLabel("x" + count.ToString());
                metric.SetText(nearest.HasValue ? FormatCountdown(nearest.Value.LocalDateTime, isWeekly: true) : "-");
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                metric.SetLabel("-");
                metric.SetText("Error");
            }
        }

        private static string? TryGetAccessToken()
        {
            try
            {
                if (!File.Exists(AuthPath)) return null;
                var json = File.ReadAllText(AuthPath);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                // auth.json 構造: { "tokens": { "access_token": "..." } }
                return root.TryGetProperty("tokens", out var tokens) &&
                       tokens.TryGetProperty("access_token", out var t)
                    ? t.GetString() : null;
            }
            catch (Exception ex) { Debug.WriteLine(ex); return null; }
        }

        public static iMonitor[] GetInstances(bool showResetCredits = false)
            => [new CodexMonitor(showResetCredits)];
    }
}
