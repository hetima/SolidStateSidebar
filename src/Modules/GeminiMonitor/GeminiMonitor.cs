using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SSS.Core;
using SSS.Module.UsageMonitor;
using SSS.Utilities;

namespace SSS.Module.GeminiMonitor
{
    /// <summary>
    /// 公式の Antigravity CLI（agy usage --json）から Gemini の使用量を取得する。
    /// 本アプリは Google の認証情報を読まず、API も直接呼ばない。
    /// </summary>
    public class GeminiMonitor : UsageMonitorBase
    {
        private static readonly SemaphoreSlim _lock = new(1, 1);

        public GeminiMonitor() : base("gemini", "Gemini", "gemini.svg")
        {
            Metrics =
            [
                new UsageMetric(MetricKey.Gemini5h, "5h"),
                new UsageMetric(MetricKey.Gemini1w, "1w"),
            ];
        }

        protected override async Task RefreshAsync(ResetTimeDisplay shortDisplay, ResetTimeDisplay longDisplay)
        {
            var agy = FindAgy();
            if (agy == null) { SetAll("Not installed"); return; }

            // agy を同時に複数起動しない
            await _lock.WaitAsync();
            try
            {
                // 本アプリは管理者権限で動くが、agy はユーザーが書き換え可能な場所にあるため昇格せずに起動する
                var (exitCode, output) = UnelevatedProcess.Run(
                    agy, "usage --json", Path.GetDirectoryName(agy)!, TimeSpan.FromSeconds(30));
                if (exitCode != 0) { SetAll("Error"); return; }

                var (shortText, weeklyText) = ParseUsage(output, shortDisplay, longDisplay);
                Metric(0).SetText(shortText);
                Metric(1).SetText(weeklyText);
            }
            finally
            {
                _lock.Release();
            }
        }

        private static string? FindAgy()
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var path = Environment.GetEnvironmentVariable("PATH") ?? "";

            return path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Prepend(Path.Combine(local, "agy", "bin"))
                .Where(Path.IsPathFullyQualified)
                .Select(dir => Path.Combine(dir, "agy.exe"))
                .FirstOrDefault(File.Exists);
        }

        /// <summary>
        /// command.data.groups[] の "Gemini ..." グループから週次枠とそれ以外（5h 枠）を整形する。
        /// 枠がないプランでは "-"。グループ自体がない場合は例外（呼び出し元で "Error"）。
        /// </summary>
        private static (string Short, string Weekly) ParseUsage(string json, ResetTimeDisplay shortDisplay, ResetTimeDisplay longDisplay)
        {
            using var doc = JsonDocument.Parse(json);
            var group = doc.RootElement.GetProperty("command").GetProperty("data").GetProperty("groups")
                .EnumerateArray()
                .First(g => g.GetProperty("name").GetString()!.StartsWith("Gemini", StringComparison.OrdinalIgnoreCase));

            string shortText = "-", weeklyText = "-";
            foreach (var bucket in group.GetProperty("buckets").EnumerateArray())
            {
                bool isWeekly = bucket.GetProperty("window").GetString() == "weekly";
                var text = FormatBucket(bucket, isWeekly, isWeekly ? longDisplay : shortDisplay);
                if (isWeekly) weeklyText = text;
                else shortText = text;
            }

            return (shortText, weeklyText);
        }

        private static string FormatBucket(JsonElement bucket, bool isWeekly, ResetTimeDisplay display)
        {
            if (!bucket.TryGetProperty("remaining_fraction", out var r) || !r.TryGetDouble(out var remaining))
                return "-";

            // 未使用の枠は reset_time が常に「今から枠の長さ後」になるので表示しない
            DateTime? resetAt = remaining < 1 &&
                                bucket.TryGetProperty("reset_time", out var rt) &&
                                DateTimeOffset.TryParse(rt.GetString(), out var dt)
                ? dt.LocalDateTime : null;

            return FormatUsage((1 - remaining) * 100, resetAt, isWeekly, display);
        }

        public static iMonitor[] GetInstances()
            => [new GeminiMonitor()];
    }
}
