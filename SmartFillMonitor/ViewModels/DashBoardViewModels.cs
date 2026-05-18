using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using SmartFillMonitor.Models;
using SmartFillMonitor.Service;
using SmartFillMonitor.Service.Logs;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;

//主页视图模型，负责管理主页上的数据和与视图的交互逻辑
namespace SmartFillMonitor.ViewModels
{
    public partial class DashBoardViewModels : ObservableObject
    {
        // 全局设备界面状态服务，负责统一管理灯色和状态文字。
        private readonly MachineUiStateService _machineUiStateService;

        // 记录上一条条码，用于判断是否产生了新的生产记录。
        private string _lastbacode = string.Empty;

        //目标达成率
        [ObservableProperty]
        public int actualCount;

        [ObservableProperty]
        public int targetCount;

        //实时温度
        [ObservableProperty]
        public double currentTemp;

        //设定值
        [ObservableProperty]
        public double settingTemp;

        //运行时间
        [ObservableProperty]
        public double runningTime;

        //当前节拍
        [ObservableProperty]
        public double currentCycleTime;

        //标准节拍
        [ObservableProperty]
        public double standardCycleTime;

        //阀门开关
        [ObservableProperty]
        public bool valueOpen = true;

        [ObservableProperty]
        public double liquidLevel;

        //设备状态
        [ObservableProperty]
        public string deviceStatus = "未连接";

        [ObservableProperty]
        public LightState indicatorState = LightState.Off;

        //最近的10条报警记录
        public ObservableCollection<AlarmUiModel> RecentAlarms { get; } = new ObservableCollection<AlarmUiModel>();

        private readonly List<TemperatureSample> _temperatureSamples = new();
        private readonly object _temperatureLock = new();

        //构造函数，订阅PLC数据更新事件和报警事件
        public DashBoardViewModels()
        {
            var app = Application.Current as App;
            if (app?.ServiceProvider == null)
            {
                throw new InvalidOperationException("服务容器尚未初始化");
            }

            _machineUiStateService = app.ServiceProvider.GetRequiredService<MachineUiStateService>();
            DeviceStatus = _machineUiStateService.DeviceStatusText;
            IndicatorState = _machineUiStateService.IndicatorState;

            PlcService.DataReceived += OnDataReceived;
            AlarmService.AlarmTriggered += AlarmService_AlarmTriggered;
            _machineUiStateService.PropertyChanged += MachineUiStateService_PropertyChanged;
        }

        // 当全局状态变化时，同步刷新主页上的设备状态和灯色显示。
        private void MachineUiStateService_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                if (e.PropertyName == nameof(MachineUiStateService.DeviceStatusText))
                {
                    DeviceStatus = _machineUiStateService.DeviceStatusText;
                }

                if (e.PropertyName == nameof(MachineUiStateService.IndicatorState))
                {
                    IndicatorState = _machineUiStateService.IndicatorState;
                }
            });
        }

        //当报警事件触发时，将新的报警记录添加到最近的报警列表中，并保持列表最多显示10条记录
        private void AlarmService_AlarmTriggered(object? sender, AlarmRecord e)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                RecentAlarms.Insert(0, AlarmUiModel.FromAlarmRecord(e));
                if (RecentAlarms.Count > 10)
                {
                    RecentAlarms.RemoveAt(RecentAlarms.Count - 1);//保持列表最多显示10条记录
                }
            });
        }

        //当PLC数据更新时，更新界面上的相关数据，并在条码发生变化时记录生产数据到数据库中
        private void OnDataReceived(object? sender, DeviceState state)
        {
            if (state == null)
            {
                return;
            }

            _ = Task.Run(async () =>
            {
                // 先把实时状态交给全局状态服务，统一计算灯色和设备状态。
                _machineUiStateService.ApplyDeviceState(state);

                ActualCount = state.ActualCount;
                TargetCount = state.TargetCount;
                CurrentTemp = state.CurrentTemp;
                SettingTemp = state.SettingTemp;
                RunningTime = state.RunningTime;
                CurrentCycleTime = state.CurrentCycleTime;
                StandardCycleTime = state.StandardCycleTime;
                LiquidLevel = state.LiquidLevel;
                ValueOpen = state.ValueOpen;

                lock (_temperatureLock)
                {
                    _temperatureSamples.Add(new TemperatureSample(DateTime.Now.ToOADate(), state.CurrentTemp));
                    var cutoff = DateTime.Now.AddHours(-1).ToOADate();
                    while (_temperatureSamples.Count > 0 && _temperatureSamples[0].TimeOa < cutoff)
                    {
                        _temperatureSamples.RemoveAt(0);
                    }
                }

                var barCode = state.BarCode ?? string.Empty;

                //如果条码发生变化，记录生产数据，意味一个新产品的到来
                if (!string.IsNullOrWhiteSpace(barCode) && barCode != _lastbacode)
                {
                    _lastbacode = barCode;
                    var record = new ProductionRecord
                    {
                        Time = DateTime.Now,
                        BatchNo = barCode,
                        SettingTemp = state.SettingTemp,
                        ActualCount = state.ActualCount,
                        TargeCount = state.TargetCount,
                        IsNg = false,
                        CycleTime = state.CurrentCycleTime,
                        Operator = ""
                    };
                    await DbProvider.Fsql.Insert(record).ExecuteAffrowsAsync();
                }
            });
        }

        public IReadOnlyList<TemperatureSample> GetTemperatureSamples()
        {
            lock (_temperatureLock)
            {
                return _temperatureSamples.ToList();
            }
        }

        //开始生产按钮
        [RelayCommand]
        public async Task StartProduction()
        {
            try
            {
                // 先显示“启动中”，最终是否进入运行状态由 PLC 反馈决定。
                _machineUiStateService.MarkStarting();
                await PlcService.WriteCommandAsync("Start", true);
                await Task.Delay(200);
                LogService.Info($"发送启动命令到PLC");
            }
            catch (Exception ex)
            {
                _machineUiStateService.MarkCommandFailed("启动失败");
                LogService.Error($"发送启动命令到PLC失败", ex);
            }
        }

        //停止生产按钮
        [RelayCommand]
        public async Task StopProduction()
        {
            try
            {
                // 先显示“停止中”，最终是否停稳由 PLC 轮询数据决定。
                _machineUiStateService.MarkStopping();
                await PlcService.WriteCommandAsync("Stop", true);
                await Task.Delay(2000);
                LogService.Info($"发送停止命令到PLC");
            }
            catch (Exception ex)
            {
                _machineUiStateService.MarkCommandFailed("停止失败");
                LogService.Error($"发送停止命令到PLC失败", ex);
            }
        }

        //复位按钮
        [RelayCommand]
        public async Task ResetProduction()
        {
            try
            {
                // 复位过程中先进入处理中状态，等 PLC 数据回到待机特征后再灭灯。
                _machineUiStateService.MarkResetting();
                await PlcService.WriteCommandAsync("Stop", false);
                await Task.Delay(200);
                await PlcService.WriteCommandAsync("Reset", true);
                await Task.Delay(200);
                await PlcService.WriteCommandAsync("Reset", false);
                LogService.Info($"发送复位命令到PLC");
            }
            catch (Exception ex)
            {
                _machineUiStateService.MarkCommandFailed("复位失败");
                LogService.Error($"发送复位命令到PLC失败", ex);
            }
        }
    }

    public sealed record TemperatureSample(double TimeOa, double Temperature);
}
