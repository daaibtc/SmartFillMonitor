using System.Windows;
using System.Windows.Controls;

namespace SmartFillMonitor.UserControls
{
    public partial class StatusIndicator : UserControl
    {
        // 1. 在线状态 (bool 类型，默认值 false)
        public static readonly DependencyProperty IsOnlineProperty =
           DependencyProperty.Register(nameof(IsOnline), typeof(bool), typeof(StatusIndicator), new PropertyMetadata(false));

        public bool IsOnline
        {
            get { return (bool)GetValue(IsOnlineProperty); }
            set { SetValue(IsOnlineProperty, value); }
        }

        // 2. 警告状态 (bool 类型，默认值 false)
        public static readonly DependencyProperty IsWarningProperty =
           DependencyProperty.Register(nameof(IsWarning), typeof(bool), typeof(StatusIndicator), new PropertyMetadata(false));

        public bool IsWarning
        {
            get { return (bool)GetValue(IsWarningProperty); }
            set { SetValue(IsWarningProperty, value); }
        }

        // 3. 状态文字 (string 类型，默认值建议设为 string.Empty 或 "未知")
        public static readonly DependencyProperty StatusTextProperty =
           DependencyProperty.Register(nameof(StatusText), typeof(string), typeof(StatusIndicator), new PropertyMetadata(string.Empty));

        public string StatusText
        {
            get { return (string)GetValue(StatusTextProperty); }
            set { SetValue(StatusTextProperty, value); }
        }

        public StatusIndicator()
        {
            InitializeComponent();
        }
    }
}