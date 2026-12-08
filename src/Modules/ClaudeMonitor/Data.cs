using Newtonsoft.Json;
using SSS.Core;
using SSS.Module.UsageMonitor;

namespace SSS.Module.ClaudeMonitor
{
    [JsonObject(MemberSerialization.OptIn)]
    public class Data : UsageModuleData
    {
        public Data()
        {
            Order = 2;
            Hardware = [new HardwareConfig() { ID = "claude", Name = "Claude", ActualName = "Claude" }];
        }

        [JsonIgnore]
        public override string Name => "Claude";

        public static Data Default => new Data { Enabled = false };
    }
}
