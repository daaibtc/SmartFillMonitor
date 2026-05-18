using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


//设备设置类
namespace SmartFillMonitor.Models
{

    public class DeviceSetting
    {
        //串口配置
        public string PortName { get; set; } = "COM3";
        public int BaudRate { get; set; } = 9600;

        public int DataBits { get; set; } = 8;

        public string StopBits { get; set; } = "One";

        public string Parity { get; set; } = "None";

        //系统设置
        public bool AutoContent { get; set; } = true;

        public bool AlarmSound { get; set; } = true;

        public bool DebugLogMode { get; set; } = false;





    }
}


