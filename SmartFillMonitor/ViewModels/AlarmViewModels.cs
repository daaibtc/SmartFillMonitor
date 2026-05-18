using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartFillMonitor.Models;
using SmartFillMonitor.Service;
using SmartFillMonitor.Service.Logs;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using static SmartFillMonitor.Models.AlarmRecord;

//报警页面视图模型，负责管理报警页面上的数据和与视图的交互逻辑
namespace SmartFillMonitor.ViewModels
{
    /// <summary>
    /// 报警页面视图模型
    /// </summary>
    public partial class AlarmViewModels : ObservableObject
    {
        [ObservableProperty]
        private ObservableCollection<AlarmUiModel> activeAlarms = new();//当前活动报警列表

        [ObservableProperty]
        private ObservableCollection<AlarmUiModel> historyAlarms = new();//历史报警列表

        [ObservableProperty]
        private int activeAlarmCount;//当前活动报警数量

        [ObservableProperty]
        private DateTime historyStartDate = DateTime.Today.AddDays(-1);//默认查询最近一天的历史报警

        [ObservableProperty]
        private DateTime historyEndDate = DateTime.Today;//默认查询到今天的历史报警

        //构造函数，订阅报警服务的事件并加载当前活动的报警
        public AlarmViewModels()
        {
            AlarmService.AlarmTriggered += OnAlarmTriggered;//报警触发事件
            AlarmService.AlarmRecovered += OnAlarmRecovered;//报警恢复事件
            AlarmService.AlarmAcknowledged += OnAlarmAcknowledged;//报警确认事件
            _ = LoadActiveAlarmsAsync();//异步加载当前活动的报警
        }
        //加载当前活动的报警列表
        private async Task LoadActiveAlarmsAsync()
        {
            try
            {
                //从报警服务获取当前活动的报警记录
                var records = await AlarmService.GetActiveAlarmsAsync();
                Application.Current.Dispatcher.Invoke(() =>
                {
                    //清空当前活动报警列表，并将每条报警记录转换为UI模型添加到列表中
                    ActiveAlarms.Clear();
                    foreach (var item in records)
                    {
                        ActiveAlarms.Add(AlarmUiModel.FromAlarmRecord(item));//将每条报警记录转换为UI模型并添加到活动报警列表中
                    }

                    ActiveAlarmCount = ActiveAlarms.Count;
                });
            }
            catch (Exception ex)
            {
                LogService.Error("加载活动报警失败", ex);
            }
        }
        /// <summary>
        /// 更新或插入活动报警记录到列表中
        /// </summary>
        /// <param name="record"></param>
        private void UpsertActiveAlarm(AlarmRecord record)
        {
            //将报警记录转换为UI模型
            var model = AlarmUiModel.FromAlarmRecord(record);
            var existing = ActiveAlarms.FirstOrDefault(x => x.Id == model.Id);//检查列表中是否已经存在该报警记录
            if (existing == null)
            {
                ActiveAlarms.Insert(0, model);//如果不存在，则插入到列表顶部
            }
            else
            {
                existing.UpdateFromAlarmRecord(record);//如果存在，则更新现有记录
            }

            ActiveAlarmCount = ActiveAlarms.Count;
        }
        //报警触发事件处理程序，更新活动报警列表并记录日志
        private void OnAlarmTriggered(object? sender, AlarmRecord record)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                UpsertActiveAlarm(record);
                LogService.Warn($"新报警：{record.alarmCode}，状态：{record.DynamicMessage}");
            });
        }

        //报警恢复事件处理程序，更新活动报警列表并记录日志
        private void OnAlarmRecovered(object? sender, AlarmRecord record)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                //在活动报警列表中查找对应的报警记录，如果找到则更新记录并检查是否需要从列表中移除
                var existing = ActiveAlarms.FirstOrDefault(x => x.Id == record.Id);
                if (existing != null)
                {
                    existing.UpdateFromAlarmRecord(record);
                    if (!record.IsActive && record.IsAcknowledged)//如果报警已经恢复且已确认，则从活动报警列表中移除
                    {
                        ActiveAlarms.Remove(existing);
                        ActiveAlarmCount = ActiveAlarms.Count;
                    }
                }
            });
        }
        //报警确认事件处理程序，更新活动报警列表并记录日志
        private void OnAlarmAcknowledged(object? sender, AlarmRecord record)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                //在活动报警列表中查找对应的报警记录，如果找到则更新记录并检查是否需要从列表中移除
                var existing = ActiveAlarms.FirstOrDefault(x => x.Id == record.Id);
                if (existing != null)
                {
                    existing.UpdateFromAlarmRecord(record);
                    if (!record.IsActive && record.IsAcknowledged)
                    {
                        ActiveAlarms.Remove(existing);
                        ActiveAlarmCount = ActiveAlarms.Count;
                    }
                }
            });
        }

        [RelayCommand]
        //刷新按钮 点击事件处理程序，重新加载当前活动的报警列表
        private async Task Refresh()
        {
            await LoadActiveAlarmsAsync();
        }

        [RelayCommand]//确认按钮 点击事件处理程序，确认选中的报警记录
        private async Task AcknowledegAlarm(AlarmUiModel alarm)
        {
            if (alarm == null)
            {
                return;
            }

            try
            {
                //获取当前登录用户的用户名作为操作员，如果没有登录用户则使用默认值并记录警告日志
                var operatorName = UserService.CurrentUser?.UserName;
                if (string.IsNullOrWhiteSpace(operatorName))
                {
                    operatorName = "系统";
                    LogService.Warn($"当前没有登录用户，报警确认将写入默认操作员：{alarm.Code}");
                }
                //调用报警服务的确认方法，传入报警ID和操作员名称，如果确认成功则记录信息日志，否则记录错误日志
                var success = await AlarmService.AcknowledgeAlarmAsync(alarm.Id, operatorName);
                if (success)
                {
                    LogService.Info($"确认报警成功：{alarm.Code}");
                }
            }
            catch (Exception ex)
            {
                LogService.Error($"确认报警失败：{alarm.Code}", ex);
            }
        }

        [RelayCommand]//查询历史报警按钮 点击事件处理程序，加载指定日期范围内的历史报警列表
        private async Task LoadHistoryAlarm()
        {
            //调用报警服务的查询方法，传入分页参数、日期范围和报警级别，获取历史报警记录
            var records = await AlarmService.GetAlarmHistoryAsync(
                1,
                20,
                HistoryStartDate,
                HistoryEndDate.AddDays(1),
                AlarmLevel.All);

            Application.Current.Dispatcher.Invoke(() =>
            {
                //清空历史报警列表，并将每条历史报警记录转换为UI模型添加到列表中
                HistoryAlarms.Clear();
                foreach (var item in records.Items)
                {
                    HistoryAlarms.Add(AlarmUiModel.FromAlarmRecord(item));
                }
            });
        }
    }
}

