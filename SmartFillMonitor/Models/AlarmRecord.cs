using FreeSql.DataAnnotations;
using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;

namespace SmartFillMonitor.Models
{
    /// <summary>
    /// 报警记录表
    /// </summary>
    [Table(Name = "AlarmRecord")]
    public class AlarmRecord
    {
        [Column(IsPrimary = true, IsIdentity = true)]
        public long Id { get; set; }

        public AlarmCode alarmCode { get; set; }//报警代码，枚举类型

        public AlarmLevel alarmLevel { get; set; }//报警级别，枚举类型

        public DateTime StartTime { get; set; }//报警开始时间

        public DateTime EndTime { get; set; }//报警结束时间

        public double? Duration { get; set; }//报警持续时间，单位为秒

        public bool IsActive { get; set; } = true;//报警是否处于活动状态

        public bool IsAcknowledged { get; set; } = false;//报警是否已确认
        public DateTime? AckTime { get; set; }//报警确认时间

        public string? AckUser { get; set; }//报警确认用户

        public string? DynamicMessage { get; set; }//报警动态信息
        public string? Description { get; set; }//报警描述信息

        public enum AlarmLevel
        {
            [System.ComponentModel.Description("所有")]
            All = 0,
            [System.ComponentModel.Description("提示")]
            Info = 1,
            [System.ComponentModel.Description("警告")]
            Warning = 2,
            [System.ComponentModel.Description("错误")]
            Error = 3,
            [System.ComponentModel.Description("致命")]
            Critical = 4,
        }

        public enum AlarmCode
        {
            [System.ComponentModel.Description("无")]
            None = 0,

            [System.ComponentModel.Description("原料液位过低")]
            LowLiquidLevel = 1001,
            [System.ComponentModel.Description("压缩空气压力偏低")]
            LowAirPressure = 2001,
            [System.ComponentModel.Description("加热温度过高")]
            HighTemperature = 3001,
            [System.ComponentModel.Description("PLC通信故障")]
            PLCFault = 4001,
            [System.ComponentModel.Description("系统内部故障")]
            SystemError = 5001,

        }
    }

    /// <summary>
    /// 报警列表展示模型，供界面绑定使用
    /// </summary>
    public class AlarmUiModel : INotifyPropertyChanged
    {
        private long _id;
        private string _code = string.Empty;
        private string _title = string.Empty;
        private string _timeStr = string.Empty;
        private string _description = string.Empty;
        private string _durationText = string.Empty;
        private string _ackUser = string.Empty;
        private string _statusText = string.Empty;
        private bool _isActive;
        private bool _isAcknowledged;

        public long Id
        {
            get => _id;
            set
            {
                if (value == _id) return;
                _id = value;
                OnPropertyChanged();
            }
        }

        public string Code
        {
            get => _code;
            set
            {
                if (value == _code) return;
                _code = value;
                OnPropertyChanged();
            }
        }

        public string Title
        {
            get => _title;
            set
            {
                if (value == _title) return;
                _title = value;
                OnPropertyChanged();
            }
        }

        public string TimeStr
        {
            get => _timeStr;
            set
            {
                if (value == _timeStr) return;
                _timeStr = value;
                OnPropertyChanged();
            }
        }

        public string Description
        {
            get => _description;
            set
            {
                if (value == _description) return;
                _description = value;
                OnPropertyChanged();
            }
        }

        public string DurationText
        {
            get => _durationText;
            set
            {
                if (value == _durationText) return;
                _durationText = value;
                OnPropertyChanged();
            }
        }

        public string AckUser
        {
            get => _ackUser;
            set
            {
                if (value == _ackUser) return;
                _ackUser = value;
                OnPropertyChanged();
            }
        }

        public bool IsActive
        {
            get => _isActive;
            set
            {
                if (value == _isActive) return;
                _isActive = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusText));
            }
        }

        public bool IsAcknowledged
        {
            get => _isAcknowledged;
            set
            {
                if (value == _isAcknowledged) return;
                _isAcknowledged = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(CanAcknowledge));
            }
        }

        public bool CanAcknowledge => !IsAcknowledged;

        public string StatusText
        {
            get => _statusText;
            set
            {
                if (value == _statusText) return;
                _statusText = value;
                OnPropertyChanged();
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        /// 根据AlarmRecord更新UI模型属性
        public void UpdateFromAlarmRecord(AlarmRecord record)
        {
            Id = record.Id;
            Code = $"E{(int)record.alarmCode}";
            Title = record.alarmLevel.GetDescription();
            TimeStr = record.StartTime.ToString("MM-dd HH:mm:ss");
            Description = record.Description ?? string.Empty;// DurationText显示为秒，保留两位小数，如果没有值则显示"-"
            DurationText = record.Duration.HasValue ? record.Duration.Value.ToString("0.##") : "-";
            AckUser = string.IsNullOrWhiteSpace(record.AckUser) ? "-" : record.AckUser;
            IsActive = record.IsActive;
            IsAcknowledged = record.IsAcknowledged;
            // 根据IsAcknowledged和IsActive的组合状态设置StatusText
            StatusText = (record.IsAcknowledged, record.IsActive) switch
            {
                (true, true) => "已确认，等待恢复",
                (true, false) => "已确认",
                (false, true) => "待确认",
                (false, false) => "已恢复待确认"
            };
        }
        // 从AlarmRecord创建AlarmUiModel实例
        public static AlarmUiModel FromAlarmRecord(AlarmRecord record)
        {
            var model = new AlarmUiModel();
            model.UpdateFromAlarmRecord(record);
            return model;
        }
    }

    /// <summary>
    /// 枚举描述扩展
    /// </summary>
    public static class EnumExtensions
    {
        public static string GetDescription(this Enum value)
        {
            var field = value.GetType().GetField(value.ToString());
            var attribute = field?.GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false).FirstOrDefault() as System.ComponentModel.DescriptionAttribute;
            return attribute != null ? attribute.Description : value.ToString();
        }
    }
}



