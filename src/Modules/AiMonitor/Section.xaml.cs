using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using SSS.Core;

namespace SSS.Module.AiMonitor
{
    public partial class Section : UserControl
    {
        public Section()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is not MonitorPanel panel) return;

            // 自動更新開始（初回取得含む）
            foreach (var monitor in panel.Monitors.OfType<AiMonitor>())
                monitor.StartAutoRefresh(panel.AutoRefresh, panel.ShortResetDisplay, panel.LongResetDisplay);

            var style = panel.SectionHeaderStyle;

            // None のときヘッダー行ごと非表示
            HeaderPanel.Visibility = style == SectionHeaderStyle.None
                ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;

            // NoIcon/None のときアイコン非表示
            IconImage.Visibility = (style == SectionHeaderStyle.NoIcon || style == SectionHeaderStyle.None)
                ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
        }

        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not MonitorPanel panel) return;
            foreach (var monitor in panel.Monitors.OfType<AiMonitor>())
                monitor.ManualRefresh(panel.ShortResetDisplay, panel.LongResetDisplay);
        }
    }
}
