using Newtonsoft.Json;
using SSS.Core;
using SSS.Module.UsageMonitor;

namespace SSS.Module.CodexMonitor
{
    [JsonObject(MemberSerialization.OptIn)]
    public class Data : UsageModuleData
    {
        public Data()
        {
            Order = 1;
            Hardware = [new HardwareConfig() { ID = "codex", Name = "Codex", ActualName = "Codex" }];
        }

        [JsonIgnore]
        public override string Name => "Codex";

        private bool _showResetCredits = false;

        [JsonProperty("showResetCredits")]
        public bool ShowResetCredits
        {
            get => _showResetCredits;
            set => SetProperty(ref _showResetCredits, value);
        }

        public static Data Default => new Data { Enabled = false };
    }
}
