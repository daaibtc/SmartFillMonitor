using CommunityToolkit.Mvvm.ComponentModel;
using SmartFillMonitor.Models;
using System;
using System.Threading.Tasks;
using System.Windows;

/// <summary>
namespace SmartFillMonitor.Service
{
    public enum MachineCommandState
    {
        None = 0,
        Starting = 1,
        Stopping = 2,
        Resetting = 3,
    }

    /// <summary>
    /// 负责设备状态、状态灯和报警联动的全局状态服务
    /// </summary>
    public partial class MachineUiStateService : ObservableObject
    {
        private int _lastActualCount;// 用于推断设备是否在运行
        private bool _lastHasFault;// 用于记录上一次的故障状态，避免重复触发PLC故障报警
        private bool _lastLowLiquidLevelAlarm;// 用于记录上一次的低液位报警状态，避免重复触发报警
        private bool _lastHighTemperatureAlarm;// 用于记录上一次的高温报警状态，避免重复触发报警
        private bool _lastLowAirPressureAlarm;// 用于记录上一次的低气压报警状态，避免重复触发报警
        private bool _lastIsRunning;// 用于记录上一次的运行状态，辅助推断当前状态
        private bool _lastIsResetting;// 用于记录上一次的复位状态，辅助推断当前状态
        private bool _lastKnownHasFault;// 用于记录上一次已知的故障状态，辅助推断当前状态

        // 设备状态推断的阈值，可以根据实际情况调整
        private const double LowLiquidLevelThreshold = 20.0;// 液位低于20%时触发报警
        private const double HighTemperatureDeltaThreshold = 10.0;// 当前温度比设定温度高10度时触发报警
        private const double LowAirPressureThreshold = 0.5;// 气压低于0.5时触发报警

        [ObservableProperty]
        private LightState indicatorState = LightState.Off;// 设备状态指示灯状态

        [ObservableProperty]
        private string deviceStatusText = "未连接";// 设备状态文本

        [ObservableProperty]
        private bool isPlcConnected;// PLC连接状态

        [ObservableProperty]
        private bool hasActiveAlarm;// 是否有未处理的报警

        [ObservableProperty]
        private MachineCommandState pendingCommand = MachineCommandState.None;// 当前正在执行的命令状态


        public MachineUiStateService()
        {
            PlcService.ConnectionChanged += OnConnectionChanged;// 监听PLC连接状态变化事件
            AlarmService.AlarmTriggered += OnAlarmTriggered;// 监听报警触发事件
            AlarmService.AlarmRecovered += OnAlarmRecovered;// 监听报警恢复事件
            AlarmService.AlarmAcknowledged += OnAlarmAcknowledged;// 监听报警确认事件
        }

        // 以下方法用于在发送命令后标记当前的命令状态，并更新设备状态文本和指示灯状态
        public void MarkStarting()
        {
            PendingCommand = MachineCommandState.Starting;
            DeviceStatusText = "启动中...";
            RecalculateIndicator();
        }

        public void MarkStopping()
        {
            PendingCommand = MachineCommandState.Stopping;
            DeviceStatusText = "停止中...";
            RecalculateIndicator();
        }

        public void MarkResetting()
        {
            PendingCommand = MachineCommandState.Resetting;
            DeviceStatusText = "复位中...";
            RecalculateIndicator();
        }

        public void MarkCommandFailed(string statusText)
        {
            PendingCommand = MachineCommandState.None;
            DeviceStatusText = statusText;
            IndicatorState = LightState.Red;
        }
        // 该方法是核心，用于根据PLC反馈的设备状态信息推断当前设备状态，并更新UI显示和报警状态
        public void ApplyDeviceState(DeviceState state)
        {
            if (state == null)//防空指针：第一道防线，如果 PLC 通讯断开或未取到数据，直接退出，防止软件崩溃
            {
                return;
            }

            //产量增量检测：通过对比本次和上次的 ActualCount（实际产量），得出一个布尔值 actualCountIncreased。这个变量不仅用于统计，更是后续推断设备是否在运行的重要依据
            bool actualCountIncreased = state.ActualCount > _lastActualCount;
            _lastActualCount = state.ActualCount;

            bool looksRunningByInference = state.ValueOpen || actualCountIncreased || state.CurrentCycleTime > 0;//（推断运行）：如果 PLC 没说自己是否在运行，软件就自己猜。只要“阀门打开”、“产量增加”或“当前循环时间>0”三者满足其一，就认定设备在转
            bool isRunning = state.IsRunning ?? looksRunningByInference;//（最终运行状态）：如果 PLC 说了设备在运行，就信它；如果 PLC 没说，那就用软件自己的推断结果。这个设计是为了兼容不同PLC的反馈差异，有些PLC可能直接告诉你设备在运行，有些可能需要你自己根据各种指标来判断。
            bool isStopped = state.IsStopped ?? (!isRunning && !state.ValueOpen);//（停止状态）：如果 PLC 说了设备在停止，就信它；如果 PLC 没说，那就根据“设备不在运行且阀门没开”来判断设备是否停止。这也是为了兼容不同PLC的反馈差异。
            bool isResetting = state.IsResetting ?? (PendingCommand == MachineCommandState.Resetting && !isRunning);//（复位状态）：如果 PLC 说了设备在复位，就信它；如果 PLC 没说，那就根据“当前正在执行复位命令且设备不在运行”来判断设备是否在复位。这是因为复位过程中设备通常不会在运行，所以这个条件可以帮助我们推断出复位状态。
            bool hasFault = state.HasFault ?? false;//（故障状态）：如果 PLC 说了设备有故障，就信它；如果 PLC 没说，那就默认设备没有故障。这里没有推断逻辑，因为故障状态通常比较明确，软件很难通过其他指标来准确推断。

            _lastIsRunning = isRunning;// 更新上一次的运行状态，这个状态不仅用于下一次的推断，还可以在UI显示中作为参考，告诉用户设备之前是运行还是停止。
            _lastIsResetting = isResetting;
            _lastKnownHasFault = hasFault;


            //state.SettingTemp > 0 和 state.AirPressure > 0 是为了防止传感器断线或 PLC 没配置时，读取到 0 而触发误报警
            bool lowLiquidLevel = state.LiquidLevel <= LowLiquidLevelThreshold;//（液位过低）：如果液位低于阈值，就触发报警。
            bool highTemperature = state.SettingTemp > 0 && state.CurrentTemp >= state.SettingTemp + HighTemperatureDeltaThreshold;//（温度过高）：如果当前温度超过设定温度加上阈值，就触发报警。
            bool lowAirPressure = state.AirPressure > 0 && state.AirPressure <= LowAirPressureThreshold;//（空气压力过低）：如果空气压力低于阈值，就触发报警。

            // 故障报警：如果当前检测到有故障，并且上一次没有故障，就触发PLC故障报警；如果当前没有故障，并且上一次有故障，就恢复PLC故障报警。这个逻辑确保了只有在状态发生变化时才会触发或恢复报警，避免了重复的报警记录。
            if (hasFault && !_lastHasFault)
            {
                _ = AlarmService.TriggerAlarmAsync(new AlarmRecord
                {
                    alarmCode = AlarmRecord.AlarmCode.PLCFault,
                    alarmLevel = AlarmRecord.AlarmLevel.Error,
                    StartTime = DateTime.Now,
                    EndTime = DateTime.Now,
                    Duration = null,
                    IsActive = true,
                    IsAcknowledged = false,
                    DynamicMessage = "PLC 反馈故障位为 1",
                    Description = "PLC 检测到故障，请检查通信、传感器和现场设备状态。"
                });
            }
            else if (!hasFault && _lastHasFault)
            {
                _ = AlarmService.RecoverAlarmAsync(AlarmRecord.AlarmCode.PLCFault);// 恢复PLC故障报警
            }

            // 更新上一次的故障状态，这个状态不仅用于下一次的推断，还可以在UI显示中作为参考，告诉用户设备之前是有故障还是没有故障。
            _lastHasFault = hasFault;
            UpdateProcessAlarm(lowLiquidLevel, ref _lastLowLiquidLevelAlarm, AlarmRecord.AlarmCode.LowLiquidLevel, AlarmRecord.AlarmLevel.Warning, $"液位过低，当前液位 {state.LiquidLevel:F2}%", "原料液位过低，请及时补料。");
            UpdateProcessAlarm(highTemperature, ref _lastHighTemperatureAlarm, AlarmRecord.AlarmCode.HighTemperature, AlarmRecord.AlarmLevel.Error, $"加热温度过高，当前 {state.CurrentTemp:F2}℃，设定 {state.SettingTemp:F2}℃", "加热温度高于设定值，请检查加热系统。");
            UpdateProcessAlarm(lowAirPressure, ref _lastLowAirPressureAlarm, AlarmRecord.AlarmCode.LowAirPressure, AlarmRecord.AlarmLevel.Warning, $"压缩空气压力偏低，当前 {state.AirPressure:F2}bar", "压缩空气压力偏低，请检查气源与管路。");

            switch (PendingCommand)
            {
                case MachineCommandState.Starting:
                    if (isRunning)
                    {
                        PendingCommand = MachineCommandState.None;
                        DeviceStatusText = "运行中...";
                    }
                    break;
                case MachineCommandState.Stopping:
                    if (isStopped)
                    {
                        PendingCommand = MachineCommandState.None;
                        DeviceStatusText = "已停止";
                    }
                    break;
                case MachineCommandState.Resetting:
                    if (!isResetting && isStopped)
                    {
                        PendingCommand = MachineCommandState.None;
                        DeviceStatusText = "已就绪";
                    }
                    break;
                case MachineCommandState.None:
                    if (hasFault)
                    {
                        DeviceStatusText = "故障中...";
                    }
                    else if (isResetting)
                    {
                        DeviceStatusText = "复位中...";
                    }
                    else if (isRunning)
                    {
                        DeviceStatusText = "运行中...";
                    }
                    else if (isStopped && IsPlcConnected)
                    {
                        DeviceStatusText = "已就绪";
                    }
                    break;
            }

            if (HasActiveAlarm && !hasFault)
            {
                DeviceStatusText = "报警待确认...";
            }

            RecalculateIndicator(isRunning, isResetting, hasFault);
        }

        // 该方法用于更新过程相关的报警状态，避免重复触发相同的报警记录
        private void UpdateProcessAlarm(
            bool isAlarm,
            ref bool lastAlarmState,
            AlarmRecord.AlarmCode alarmCode,
            AlarmRecord.AlarmLevel alarmLevel,
            string dynamicMessage,
            string description)
        {
            if (isAlarm && !lastAlarmState)// 如果当前状态需要报警，并且上一次没有报警，就触发新的报警记录
            {
                _ = AlarmService.TriggerAlarmAsync(new AlarmRecord
                {
                    alarmCode = alarmCode,
                    alarmLevel = alarmLevel,
                    StartTime = DateTime.Now,
                    EndTime = DateTime.Now,
                    Duration = null,
                    IsActive = true,
                    IsAcknowledged = false,
                    DynamicMessage = dynamicMessage,
                    Description = description
                });
            }
            else if (!isAlarm && lastAlarmState)
            {
                _ = AlarmService.RecoverAlarmAsync(alarmCode);// 如果当前状态不需要报警，并且上一次有报警，就恢复报警
            }

            lastAlarmState = isAlarm;
        }

        // 以下方法用于处理PLC连接状态变化和报警事件，更新UI显示和指示灯状态
        private void OnConnectionChanged(object? sender, bool isConnected)
        {
            IsPlcConnected = isConnected;// 更新PLC连接状态，这个状态不仅用于UI显示，还会影响设备状态的推断和报警逻辑
            if (!isConnected)
            {
                PendingCommand = MachineCommandState.None;
                DeviceStatusText = "PLC 离线";
            }
            else if (string.Equals(DeviceStatusText, "PLC 离线", StringComparison.Ordinal))
            {
                DeviceStatusText = "已连接";
            }

            RecalculateIndicator();
        }

        // PLC故障报警、过程报警和报警确认都会调用这个方法来刷新当前的报警状态，从而更新设备状态文本和指示灯状态，确保UI显示与实际状态保持一致。
        private void OnAlarmTriggered(object? sender, AlarmRecord record)
        {
            HasActiveAlarm = true;// 更新是否有未处理的报警状态，这个状态不仅用于UI显示，还会影响设备状态文本和指示灯状态的计算
            DeviceStatusText = "报警待确认...";
            RecalculateIndicator();
        }

        // 报警恢复事件处理方法：当报警被恢复时，刷新报警状态，更新设备状态文本和指示灯状态。
        private async void OnAlarmRecovered(object? sender, AlarmRecord record)
        {
            await RefreshAlarmStateAsync();
        }
        // 报警确认事件处理方法：当报警被确认时，刷新报警状态，更新设备状态文本和指示灯状态。
        private async void OnAlarmAcknowledged(object? sender, AlarmRecord record)
        {
            await RefreshAlarmStateAsync();
        }

        // 该方法用于刷新当前的报警状态，查询是否有未处理的报警，并根据结果更新设备状态文本和指示灯状态。这个方法被报警恢复和确认事件调用，确保每次报警状态发生变化时UI都能及时更新。
        private async Task RefreshAlarmStateAsync()
        {
            var hasPendingAlarm = await AlarmService.HasOpenAlarmAsync();// 查询是否有未处理的报警，这个方法可能涉及数据库查询或其他异步操作，所以使用了 async/await 来避免阻塞UI线程
            Application.Current.Dispatcher.Invoke(() =>
            {

                HasActiveAlarm = hasPendingAlarm;
                if (hasPendingAlarm)
                {
                    DeviceStatusText = "报警待确认...";
                }
                else
                {
                    DeviceStatusText = ResolveDeviceStatusText();// 如果没有未处理的报警，则根据设备状态计算设备状态文本
                }

                RecalculateIndicator();
            });
        }
        // 该方法用于根据当前的PLC连接状态、命令状态、故障状态、运行状态和复位状态来计算设备状态文本。这个方法被 RefreshAlarmStateAsync 调用，当报警状态发生变化时需要重新计算设备状态文本。
        private string ResolveDeviceStatusText()
        {
            if (!IsPlcConnected)
            {
                return "PLC 离线";
            }

            if (PendingCommand == MachineCommandState.Starting)
            {
                return "启动中...";
            }

            if (PendingCommand == MachineCommandState.Stopping)
            {
                return "停止中...";
            }

            if (PendingCommand == MachineCommandState.Resetting)
            {
                return "复位中...";
            }

            if (_lastKnownHasFault)
            {
                return "故障中...";
            }

            if (_lastIsResetting)
            {
                return "复位中...";
            }

            if (_lastIsRunning)
            {
                return "运行中...";
            }

            return "已就绪";
        }
        // 该方法用于根据当前的PLC连接状态、命令状态、故障状态、运行状态和报警状态来计算设备状态指示灯的颜色。这个方法被 ApplyDeviceState 和 RefreshAlarmStateAsync 调用，当设备状态发生变化时需要重新计算指示灯状态。
        private void RecalculateIndicator(bool? isRunning = null, bool? isResetting = null, bool? hasFault = null)
        {
            var running = isRunning ?? _lastIsRunning;
            var resetting = isResetting ?? _lastIsResetting;
            var fault = hasFault ?? _lastKnownHasFault;

            // 指示灯状态计算逻辑：如果PLC未连接，指示灯为红色；如果有故障或未处理的报警，指示灯为红色；如果正在执行启动、停止或复位命令，或者软件推断正在复位，指示灯为黄色；如果设备在运行，指示灯为绿色；否则指示灯关闭。
            if (!IsPlcConnected)
            {
                IndicatorState = LightState.Red;
                return;
            }
            // 故障和报警优先级最高：只要有故障或者有未处理的报警，指示灯就显示红色，提醒用户需要立即关注和处理。
            if (fault || HasActiveAlarm)
            {
                IndicatorState = LightState.Red;
                return;
            }
            // 命令执行和复位状态次之：如果当前正在执行启动、停止或复位命令，或者软件推断设备正在复位，指示灯显示黄色，提示用户设备状态正在变化中。
            if (PendingCommand == MachineCommandState.Starting ||
                PendingCommand == MachineCommandState.Stopping ||
                PendingCommand == MachineCommandState.Resetting ||
                resetting)
            {
                IndicatorState = LightState.Yellow;
                return;
            }
            // 运行状态优先级最低：如果设备在运行，指示灯显示绿色，表示设备状态正常；如果设备不在运行且没有故障或报警，指示灯关闭，表示设备处于待机或就绪状态。
            if (running)
            {
                IndicatorState = LightState.Green;
                return;
            }

            IndicatorState = LightState.Off;
        }
    }
}
