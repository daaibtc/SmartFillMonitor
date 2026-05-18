using Serilog;
using SmartFillMonitor.Models;
using System;
using System.Threading.Tasks;

namespace SmartFillMonitor.Service.Logs
{
    /// <summary>
    /// 日志维护服务，负责定期清理过期日志，防止数据库无限增长
    /// </summary>
    public static class LogMaintenanceService
    {
        /// <summary>
        /// 默认保留天数
        /// </summary>
        public const int DefaultRetentionDays = 30;

        /// <summary>
        /// 清理超过保留天数的系统日志
        /// </summary>
        /// <param name="retentionDays">保留天数，默认30天</param>
        /// <returns>删除的记录数</returns>
        public static async Task<int> CleanupOldLogsAsync(int retentionDays = DefaultRetentionDays)
        {
            try
            {
                var cutoff = DateTime.Now.AddDays(-retentionDays);
                var deleted = await DbProvider.Fsql.Delete<SystemLog>()
                    .Where(l => l.Timestamp < cutoff)
                    .ExecuteAffrowsAsync();

                if (deleted > 0)
                {
                    Log.Information("日志清理完成：已删除 {DeletedCount} 条 {CutoffDate:yyyy-MM-dd} 之前的旧日志",
                        deleted, cutoff);
                }

                return deleted;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "清理旧日志失败");
                return 0;
            }
        }

        /// <summary>
        /// 获取当前日志总数和最早记录时间
        /// </summary>
        public static async Task<(int totalCount, DateTime? oldestTime)> GetLogStatsAsync()
        {
            try
            {
                var total = (int)await DbProvider.Fsql.Select<SystemLog>().CountAsync();
                var oldest = await DbProvider.Fsql.Select<SystemLog>()
                    .OrderBy(l => l.Timestamp)
                    .FirstAsync();

                return (total, oldest?.Timestamp);
            }
            catch
            {
                return (0, null);
            }
        }

        /// <summary>
        /// 执行数据库 VACUUM 操作，回收已删除记录占用的磁盘空间
        /// 注意：此操作会锁定数据库，仅在必要时调用
        /// </summary>
        public static async Task VacuumAsync()
        {
            try
            {
                await DbProvider.Fsql.Ado.ExecuteNonQueryAsync("VACUUM");
                Log.Information("数据库空间回收完成");
            }
            catch (Exception ex)
            {
                Log.Error(ex, "数据库空间回收失败");
            }
        }
    }
}
