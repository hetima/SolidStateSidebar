using Newtonsoft.Json;
using SSS.Core;
using SSS.Module.UsageMonitor;

namespace SSS.Module.GeminiMonitor
{
    [JsonObject(MemberSerialization.OptIn)]
    public class Data : UsageModuleData
    {
        public Data()
        {
            Order = 0;
            Hardware = [new HardwareConfig() { ID = "gemini", Name = "Gemini", ActualName = "Gemini" }];
        }

        [JsonIgnore]
        public override string Name => "Gemini";

        public static Data Default => new Data { Enabled = false };
    }
}
