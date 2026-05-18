using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

//Modbus寄存器地址配置类
namespace SmartFillMonitor.Models
{
    public class ModbusConfigHelper
    {
        public static readonly int ActualCount = 0;//当前产量

        public static readonly int TargetCount = 1;//总产量

        public static readonly int CurrentTemp = 2;//实时温度

        public static readonly int SettingTemp = 3;//设定温度

        public static readonly int RunningTime = 4;//运行时间


        public static readonly int CurrentCycleTime = 5;//当前节拍

        public static readonly int StandardCycleTime = 6;//总节拍

        public static readonly int LiquidLevel = 7;//当前液位

        public static readonly int ValueOpen = 8;//当前阀门是否打开

        public static readonly int AirPressure = 9;//当前气压

        // 以下索引用于承接 PLC 显式状态位。
        // 如果现场 PLC 还没有把这些状态映射出来，可以先保留，等联调后再修正地址。
        public static readonly int IsRunning = 20;//设备运行状态位

        public static readonly int IsStopped = 21;//设备停止/待机状态位

        public static readonly int IsResetting = 22;//设备复位状态位

        public static readonly int HasFault = 23;//设备故障状态位

    }
}
