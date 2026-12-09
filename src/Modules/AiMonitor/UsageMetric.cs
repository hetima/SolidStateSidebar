using SSS.Core;

namespace SSS.Module.AiMonitor
{
    /// <summary>外部サービスの使用量を表示するテキストメトリクス</summary>
    public class UsageMetric : BaseMetric
    {
        public UsageMetric(MetricKey key, string label)
            : base(key, DataType.Dynamic, label)
        {
            Text = "-";
        }

        public override bool IsNumeric => false;

        private bool _isVisible = true;

        /// <summary>設定で "Hidden" を選んだ行は表示しない</summary>
        public bool IsVisible
        {
            get => _isVisible;
            set => SetProperty(ref _isVisible, value);
        }

        public override void Update() { }

        public void SetText(string? value) => Text = value;

        /// <summary>ラベル（左側テキスト）を動的に変更する</summary>
        public void SetLabel(string value)
        {
            CustomLabel = value;
        }
    }
}
