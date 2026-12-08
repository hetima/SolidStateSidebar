using System;
using System.Diagnostics;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SSS.Core;

namespace SSS.Module.UsageMonitor
{
    /// <summary>
    /// 有料プラン使用量モニターの共通基盤。更新タイマーと表示整形を持つ。
    /// 派生クラスは <see cref="RefreshAsync"/> で取得とメトリクス反映だけを行う。
    /// </summary>
    public abstract class UsageMonitorBase : BaseMonitor
    {
        protected static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

        private Timer? _timer;
        private ResetTimeDisplay _shortDisplay = ResetTimeDisplay.Countdown;
        private ResetTimeDisplay _longDisplay  = ResetTimeDisplay.Countdown;

        protected UsageMonitorBase(string id, string name, string iconResource) : base(id, name, false)
        {
            IconResource = iconResource;
        }

        /// <summary>セクションヘッダーに表示する埋め込み SVG のファイル名</summary>
        public string IconResource { get; }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer?.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>
        /// ロード時に呼ぶ。初回即時実行 + 定期タイマーを設定する。
        /// </summary>
        public void StartAutoRefresh(AutoRefreshInterval interval, ResetTimeDisplay shortDisplay, ResetTimeDisplay longDisplay)
        {
            _shortDisplay = shortDisplay;
            _longDisplay  = longDisplay;

            _timer?.Dispose();

            int ms = interval switch
            {
                AutoRefreshInterval.OneMin  => 60_000,
                AutoRefreshInterval.FiveMin => 300_000,
                AutoRefreshInterval.TenMin  => 600_000,
                _                           => Timeout.Infinite
            };

            // 初回は即時実行
            ManualRefresh(shortDisplay, longDisplay);

            if (ms != Timeout.Infinite)
                _timer = new Timer(_ => ManualRefresh(_shortDisplay, _longDisplay), null, ms, ms);
        }

        /// <summary>手動更新：使用量を取得してメトリクスを更新する。</summary>
        public void ManualRefresh(ResetTimeDisplay shortDisplay, ResetTimeDisplay longDisplay)
        {
            SetAll("Loading...");

            Task.Run(async () =>
            {
                try
                {
                    await RefreshAsync(shortDisplay, longDisplay);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"{GetType().Name}: {ex}");
                    SetAll("Error");
                }
            });
        }

        /// <summary>取得してメトリクスに反映する。バックグラウンドスレッドで呼ばれる。</summary>
        protected abstract Task RefreshAsync(ResetTimeDisplay shortDisplay, ResetTimeDisplay longDisplay);

        protected UsageMetric Metric(int index) => (UsageMetric)Metrics![index];

        protected void SetAll(string text)
        {
            foreach (var metric in Metrics ?? [])
                (metric as UsageMetric)?.SetText(text);
        }

        /// <summary>使用率とリセット時刻を整形する。例: "45% (2:30)" / "45% (6d)"</summary>
        protected static string FormatUsage(double usedPercent, DateTime? resetAt, bool isWeekly, ResetTimeDisplay display)
        {
            if (resetAt is not DateTime at) return $"{usedPercent:0}%";

            string reset = display == ResetTimeDisplay.Absolute
                ? FormatAbsolute(at, isWeekly)
                : FormatCountdown(at, isWeekly);
            return $"{usedPercent:0}% ({reset})";
        }

        private static string FormatAbsolute(DateTime resetAt, bool isWeekly)
        {
            var remaining = resetAt - DateTime.Now;
            return isWeekly && remaining.TotalHours >= 24
                ? $"{resetAt:M/d}"
                : $"{resetAt:HH:mm}";
        }

        /// <summary>残り時間。isWeekly のとき 24h 以上は日数、それ以外は時:分</summary>
        protected static string FormatCountdown(DateTime resetAt, bool isWeekly)
        {
            var remaining = resetAt - DateTime.Now;
            if (remaining <= TimeSpan.Zero) return "0:00";
            if (isWeekly && remaining.TotalHours >= 24)
                return $"{(int)remaining.TotalDays}d";
            return $"{(int)remaining.TotalHours}:{remaining.Minutes:00}";
        }
    }
}
