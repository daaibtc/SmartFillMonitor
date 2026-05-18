using SmartFillMonitor.Models;
using SmartFillMonitor.Service.Logs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static SmartFillMonitor.Models.AlarmRecord;

namespace SmartFillMonitor.Service
{
    /// <summary>
    /// 报警服务，负责报警触发、恢复、确认和查询。
    /// </summary>
    public class AlarmService
    {

        public static event EventHandler<AlarmRecord>? AlarmTriggered;
        public static event EventHandler<AlarmRecord>? AlarmRecovered;
        public static event EventHandler<AlarmRecord>? AlarmAcknowledged;//报警确认事件，订阅者可以在报警被人工确认时接收通知，更新UI界面或执行相关操作


        /// <summary>
        /// 触发报警。相同报警码在未关闭前只保留一条记录。
        /// </summary>
        public static async Task TriggerAlarmAsync(AlarmRecord alarmRecord)
        {
            try
            {
                //实现过程：首先检查数据库中是否已经存在相同报警码且未关闭的记录（IsActive为true或IsAcknowledged为false），如果存在则不再新增记录，直接返回。
                var isAlreadyOpen = await DbProvider.Fsql.Select<AlarmRecord>()
                    .Where(a => a.alarmCode == alarmRecord.alarmCode && (a.IsActive || !a.IsAcknowledged))
                    .AnyAsync();
                if (isAlreadyOpen)
                {
                    return;
                }
                //如果不存在，则新增一条记录，设置IsActive为true，StartTime为当前时间，EndTime和Duration保持默认值。
                await DbProvider.Fsql.Insert(alarmRecord).ExecuteAffrowsAsync();

                var latestRecord = await DbProvider.Fsql.Select<AlarmRecord>()
                    .Where(a => a.alarmCode == alarmRecord.alarmCode && (a.IsActive || !a.IsAcknowledged))
                    .OrderByDescending(a => a.Id)
                    .FirstAsync();
                if (latestRecord != null)
                {
                    alarmRecord = latestRecord;
                }

                LogService.Warn($"触发报警：{alarmRecord.alarmCode}，内容：{alarmRecord.DynamicMessage}");
                AlarmTriggered?.Invoke(null, alarmRecord);
            }
            catch (Exception ex)
            {
                LogService.Error($"触发报警失败：{alarmRecord.alarmCode}", ex);
            }
        }

        /// <summary>
        /// 报警恢复。恢复后不再新增活动信号，但仍然保留在未关闭状态。
        /// </summary>
        public static async Task RecoverAlarmAsync(AlarmCode alarmCode)
        {
            try
            {
                var activeAlarm = await DbProvider.Fsql.Select<AlarmRecord>()
                    .Where(a => a.alarmCode == alarmCode && a.IsActive)
                    .FirstAsync();
                if (activeAlarm == null)
                {
                    return;
                }

                activeAlarm.IsActive = false;
                activeAlarm.EndTime = DateTime.Now;
                activeAlarm.Duration = (activeAlarm.EndTime - activeAlarm.StartTime).TotalSeconds;

                await DbProvider.Fsql.Update<AlarmRecord>()
                    .SetSource(activeAlarm)
                    .UpdateColumns(a => new { a.IsActive, a.EndTime, a.Duration })
                    .ExecuteAffrowsAsync();

                LogService.Info($"报警恢复：{activeAlarm.alarmCode}，持续时间：{activeAlarm.Duration}秒");
                AlarmRecovered?.Invoke(null, activeAlarm);
            }
            catch (Exception ex)
            {
                LogService.Error($"恢复报警失败：{alarmCode}", ex);
            }
        }

        /// <summary>
        /// 人工确认报警。
        /// </summary>
        public static async Task<bool> AcknowledgeAlarmAsync(long alarmId, string operatorName)
        {
            try
            {
                var result = await DbProvider.Fsql.Update<AlarmRecord>()
                    .Set(a => a.IsAcknowledged, true)
                    .Set(a => a.AckTime, DateTime.Now)
                    .Set(a => a.AckUser, operatorName)
                    .Where(a => a.Id == alarmId && !a.IsAcknowledged)
                    .ExecuteAffrowsAsync();

                if (result > 0)
                {
                    var acknowledgedAlarm = await DbProvider.Fsql.Select<AlarmRecord>()
                        .Where(a => a.Id == alarmId)
                        .FirstAsync();

                    if (acknowledgedAlarm != null)
                    {
                        LogService.Info($"确认报警：Id={alarmId}，操作人：{operatorName}");
                        AlarmAcknowledged?.Invoke(null, acknowledgedAlarm);
                    }

                    return true;
                }

                return false;
            }
            catch (Exception ex)
            {
                LogService.Error($"确认报警失败：Id={alarmId}", ex);
                return false;
            }
        }

        /// <summary>
        /// 查询当前活动报警。未关闭的报警都会保留在活动列表中。
        /// </summary>
        public static async Task<List<AlarmRecord>> GetActiveAlarmsAsync()
        {
            var records = await DbProvider.Fsql.Select<AlarmRecord>()
                .Where(a => a.IsActive || !a.IsAcknowledged)
                .ToListAsync();

            return records
                .OrderByDescending(a => a.IsActive)
                .ThenByDescending(a => a.StartTime)
                .ToList();
        }

        /// <summary>
        /// 查询是否还存在未关闭的报警。
        /// </summary>
        public static async Task<bool> HasOpenAlarmAsync()
        {
            //实现过程：查询是否存在任何未关闭的报警记录（IsActive为true或IsAcknowledged为false），
            return await DbProvider.Fsql.Select<AlarmRecord>()
                .Where(a => a.IsActive || !a.IsAcknowledged)
                .AnyAsync();
        }

        /// <summary>
        /// 获取历史报警记录。
        /// </summary>
        public static async Task<(List<AlarmRecord> Items, long Total)> GetAlarmHistoryAsync(
            int pageIndex,//页码，从1开始
            int pageSize,//每页记录数
            DateTime? startTime = null,//查询起始时间，默认为null表示不限制
            DateTime? endTime = null,//查询结束时间，默认为null表示不限制
            AlarmRecord.AlarmLevel alarmLevel = AlarmRecord.AlarmLevel.All)//报警级别过滤，默认为All表示不限制
        {
            try
            {
                var query = DbProvider.Fsql.Select<AlarmRecord>();

                if (startTime.HasValue)
                {
                    query = query.Where(a => a.StartTime >= startTime.Value);
                }

                if (endTime.HasValue)
                {
                    query = query.Where(a => a.EndTime <= endTime.Value);
                }

                if (alarmLevel != AlarmRecord.AlarmLevel.All)
                {
                    query = query.Where(a => a.alarmLevel == alarmLevel);
                }

                var total = await query.CountAsync();
                var list = await query
                    .OrderByDescending(a => a.StartTime)
                    .Page(pageIndex, pageSize)
                    .ToListAsync();

                return (list, total);
            }
            catch (Exception ex)
            {
                LogService.Error("获取历史报警记录失败", ex);
                return (new List<AlarmRecord>(), 0);
            }
        }
    }
}
