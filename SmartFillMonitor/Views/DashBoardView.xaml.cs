using Microsoft.Extensions.DependencyInjection;
using ScottPlot;
using ScottPlot.WPF;
using SmartFillMonitor.Models;
using SmartFillMonitor.Service;
using SmartFillMonitor.ViewModels;
using System;
using System.Windows;
using System.Windows.Controls;

namespace SmartFillMonitor.Views
{
    /// <summary>
    /// 主页监控页交互逻辑。
    /// </summary>
    public partial class DashBoardView : UserControl
    {
        private ScottPlot.Plottables.DataLogger? _logger;
        private ScottPlot.Plottables.HorizontalLine? _settingTempLine;

        public DashBoardView()
        {
            InitializeComponent();
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            var app = Application.Current as App;
            if (DataContext == null && app?.ServiceProvider != null)
            {
                DataContext = app.ServiceProvider.GetRequiredService<DashBoardViewModels>();
            }

            InitializeTemperaturePlot();
            RestoreTemperatureHistory();

            PlcService.DataReceived += OnDataReceived;
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            PlcService.DataReceived -= OnDataReceived;
        }

        private void InitializeTemperaturePlot()
        {
            TempPlot.Plot.Clear();
            _logger = TempPlot.Plot.Add.DataLogger();
            _settingTempLine = TempPlot.Plot.Add.HorizontalLine(0);
            ConfigureTemperaturePlot();
        }

        private void RestoreTemperatureHistory()
        {
            if (DataContext is not DashBoardViewModels vm || _logger == null || _settingTempLine == null)
            {
                return;
            }

            foreach (var sample in vm.GetTemperatureSamples())
            {
                _logger.Add(sample.TimeOa, sample.Temperature);
            }

            _settingTempLine.Y = vm.SettingTemp;
            TempPlot.Plot.Axes.AutoScaleY();
            TempPlot.Refresh();
        }

        private void OnDataReceived(object? sender, DeviceState state)
        {
            if (state == null)
            {
                return;
            }

            Application.Current.Dispatcher.Invoke(() =>
            {
                if (_logger == null || _settingTempLine == null)
                {
                    return;
                }

                _logger.Add(DateTime.Now.ToOADate(), state.CurrentTemp);
                _settingTempLine.Y = state.SettingTemp;
                TempPlot.Plot.Axes.AutoScaleY();
                TempPlot.Refresh();
            });
        }

        private void ConfigureTemperaturePlot()
        {
            TempPlot.Plot.FigureBackground.Color = ScottPlot.Color.FromHex("#101418");
            TempPlot.Plot.DataBackground.Color = ScottPlot.Color.FromHex("#0B0F12");

            TempPlot.Plot.Axes.DateTimeTicksBottom();
            TempPlot.Plot.Axes.Color(ScottPlot.Color.FromHex("#AEB8C2"));
            TempPlot.Plot.Axes.FrameColor(ScottPlot.Color.FromHex("#2C3A43"));
            TempPlot.Plot.Axes.Left.Label.Text = "温度 (℃)";
            TempPlot.Plot.Axes.Bottom.Label.Text = "时间";
            TempPlot.Plot.Axes.Left.Label.ForeColor = ScottPlot.Color.FromHex("#AEB8C2");
            TempPlot.Plot.Axes.Bottom.Label.ForeColor = ScottPlot.Color.FromHex("#AEB8C2");

            TempPlot.Plot.Grid.MajorLineColor = ScottPlot.Color.FromHex("#26323A");
            TempPlot.Plot.Grid.MinorLineColor = ScottPlot.Color.FromHex("#182128");
            TempPlot.Plot.Grid.MajorLineWidth = 1;

            if (_logger != null)
            {
                _logger.LineStyle.Color = ScottPlot.Color.FromHex("#32D3FF");
                _logger.LineStyle.Width = 3;
                _logger.ViewSlide(1.0 / 24.0);
            }

            if (_settingTempLine != null)
            {
                _settingTempLine.Color = ScottPlot.Color.FromHex("#FFB340");
                _settingTempLine.LineWidth = 2;
                _settingTempLine.LinePattern = LinePattern.Dashed;
            }

            TempPlot.UserInputProcessor.Disable();
            TempPlot.Refresh();
        }
    }
}
