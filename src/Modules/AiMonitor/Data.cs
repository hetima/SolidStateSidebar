using System;
using System.Collections.ObjectModel;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SSS.Core;

namespace SSS.Module.AiMonitor
{
    [JsonObject(MemberSerialization.OptIn)]
    public class Data : ObservableObject, IModuleData, ICloneable
    {
        // --- IModuleData ---

        private bool _enabled = true;

        [JsonProperty("enabled")]
        public bool Enabled
        {
            get => _enabled;
            set => SetProperty(ref _enabled, value);
        }

        private byte _order = 1;

        [JsonProperty("order")]
        public byte Order
        {
            get => _order;
            set => SetProperty(ref _order, value);
        }

        private HardwareConfig[] _hardware = [];

        /// <summary>サービスごとの表示可否・名前・並び順</summary>
        [JsonProperty("hardware")]
        public HardwareConfig[] Hardware
        {
            get => _hardware;
            set => SetProperty(ref _hardware, value);
        }

        [JsonIgnore]
        public ObservableCollection<MetricConfig> Metrics { get; set; } = [];

        [JsonIgnore]
        public string Name => Strings.AiUsage;

        [JsonIgnore]
        public ObservableCollection<HardwareConfig>? HardwareOC { get; set; }

        // --- 表示設定（全サービス共通） ---

        private SectionHeaderStyle _sectionHeaderStyle = SectionHeaderStyle.Default;

        [JsonProperty("sectionHeaderStyle")]
        public SectionHeaderStyle SectionHeaderStyle
        {
            get => _sectionHeaderStyle;
            set => SetProperty(ref _sectionHeaderStyle, value);
        }

        private AutoRefreshInterval _autoRefresh = AutoRefreshInterval.TenMin;

        [JsonProperty("autoRefresh")]
        public AutoRefreshInterval AutoRefresh
        {
            get => _autoRefresh;
            set => SetProperty(ref _autoRefresh, value);
        }

        private ResetTimeDisplay _shortResetDisplay = ResetTimeDisplay.Absolute;

        [JsonProperty("shortResetDisplay")]
        public ResetTimeDisplay ShortResetDisplay
        {
            get => _shortResetDisplay;
            set => SetProperty(ref _shortResetDisplay, value);
        }

        private ResetTimeDisplay _longResetDisplay = ResetTimeDisplay.Countdown;

        [JsonProperty("longResetDisplay")]
        public ResetTimeDisplay LongResetDisplay
        {
            get => _longResetDisplay;
            set => SetProperty(ref _longResetDisplay, value);
        }

        private bool _showResetCredits = false;

        /// <summary>Codex のリセットクレジット行を表示する</summary>
        [JsonProperty("showResetCredits")]
        public bool ShowResetCredits
        {
            get => _showResetCredits;
            set => SetProperty(ref _showResetCredits, value);
        }

        // --- Defaults & Clone ---

        public static Data Default => new Data { Enabled = false };

        /// <summary>
        /// 旧 ClaudeMonitor / CodexMonitor / GeminiMonitor の設定を引き継ぐ。どれもなければ null。
        /// 共通設定と並び順は、有効なもののうち並び順が最も上のモジュールから取る。
        /// </summary>
        public static Data? FromLegacy(JObject modules, JsonSerializer serializer)
        {
            var old = new[] { ("claude", "Claude"), ("codex", "Codex"), ("gemini", "Gemini") }
                .Select(s => (Id: s.Item1, Name: s.Item2, Json: modules[s.Item2 + "Monitor"] as JObject))
                .Where(s => s.Json != null)
                .Select(s => (s.Id, s.Name, Json: s.Json!,
                    Enabled: (bool?)s.Json!["enabled"] ?? true,
                    Order: (byte?)s.Json!["order"] ?? 0))
                .ToArray();

            if (old.Length == 0) return null;

            bool anyEnabled = old.Any(s => s.Enabled);
            var primary = old.OrderByDescending(s => s.Enabled).ThenByDescending(s => s.Order).First();

            Data data = primary.Json.ToObject<Data>(serializer)!;
            data.Enabled = anyEnabled;
            data.ShowResetCredits = (bool?)modules["CodexMonitor"]?["showResetCredits"] ?? false;
            data.Hardware = old.Select(s =>
            {
                var name = (string?)(s.Json["hardware"] as JArray)?.FirstOrDefault()?["Name"];
                return new HardwareConfig()
                {
                    ID = s.Id,
                    Name = string.IsNullOrEmpty(name) || name == s.Name ? null : name,
                    ActualName = s.Name,
                    // どれも有効でなかった場合は、モジュールを有効にしたとき全サービスが出るようにする
                    Enabled = !anyEnabled || s.Enabled,
                    Order = s.Order
                };
            }).ToArray();

            return data;
        }

        public Data Clone()
        {
            Data clone = (Data)MemberwiseClone();
            clone.Hardware = clone.Hardware.Select(h => h.Clone()).ToArray();
            clone.Metrics = [];
            clone.HardwareOC = null;
            return clone;
        }

        object ICloneable.Clone() => Clone();
        IModuleData IModuleData.Clone() => Clone();
    }
}
