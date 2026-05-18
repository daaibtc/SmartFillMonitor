using SmartFillMonitor.Models;
using System.Windows;
using System.Windows.Controls;

namespace SmartFillMonitor.UserControls
{
    public partial class StatusLight : UserControl
    {
        // 1. 修改注册类型为 LightState
        // 2. 修改默认值为 LightState.Off (或其他你定义的初始枚举值)
        public static readonly DependencyProperty StateProperty =
            DependencyProperty.Register(
                nameof(State),
                typeof(LightState),
                typeof(StatusLight),
                new PropertyMetadata(LightState.Off));

        public LightState State
        {
            get { return (LightState)GetValue(StateProperty); }
            set { SetValue(StateProperty, value); }
        }

        public StatusLight()
        {
            InitializeComponent();
        }
    }
}