//
namespace SmartFillMonitor.Models
{
  
    public class DeviceState
    {
        public int ActualCount { get; set; }//当前产量
        public int TargetCount { get; set; }//总产量
        public double CurrentTemp { get; set; }//实时温度
        public double SettingTemp { get; set; }//设定温度
        public double RunningTime { get; set; }//运行时间
        public double CurrentCycleTime { get; set; }//当前节拍
        public double StandardCycleTime { get; set; }//总节拍
        public bool ValueOpen { get; set; }//当前阀门是否打开
        public double LiquidLevel { get; set; }//当前液位
        public double AirPressure { get; set; }//当前气压
        public string BarCode { get; set; } = string.Empty;

        public bool? IsRunning { get; set; }//设备运行状态位
        public bool? IsStopped { get; set; }//设备停止/待机状态位
        public bool? IsResetting { get; set; }//设备复位状态位
        public bool? HasFault { get; set; }//设备故障状态位
    }
}
