using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartFillMonitor.Models;
using SmartFillMonitor.Service;
using SmartFillMonitor.Service.Logs;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

//日志查看和管理的ViewModel，负责处理日志数据的加载、搜索、分页、导出和清理等功能，并与UI界面进行交互。
namespace SmartFillMonitor.ViewModels
{
    public partial class LogsViewModels : ObservableObject
    {
        [ObservableProperty]
        private DateTime startDate = DateTime.Today;
        [ObservableProperty]
        private DateTime endDate = DateTime.Today.AddDays(1).AddSeconds(-1);
        [ObservableProperty]
        private string selectedLogLevel = "All";

        public ObservableCollection<string> LogLevels { get; } = new() { "All", "Debug", "Information", "Warning", "Error" };

        [ObservableProperty]
        private ObservableCollection<SystemLog> logs = new();
        [ObservableProperty]
        private bool isBusy;
        [ObservableProperty]
        private int totalCount;
        [ObservableProperty]
        private int pageIndex;
        [ObservableProperty]
        private string searchText = "";

        private const int pageSize = 50;

        public LogsViewModels() { _ = LoadLogAsync(); }

        [RelayCommand]
        private async Task SearchAsync() { PageIndex = 1; await LoadLogAsync(); }

        [RelayCommand]
        private async Task PrevPage() { if (PageIndex < 1) return; PageIndex--; await LoadLogAsync(); }

        [RelayCommand]
        private async Task NextPage() { if (Logs.Count < pageSize) return; PageIndex++; await LoadLogAsync(); }

        //导出日志数据到CSV文件，包含时间、级别、消息和异常信息，文件名包含当前时间戳，导出完成后显示文件路径。
        [RelayCommand]
        private async Task ExportAsync()
        {
            var query = BuilQuery();
            var allData = await query.OrderByDescending(x => x.Timestamp).ToListAsync();
            if (allData.Count == 0) { MessageBox.Show("No data to export"); return; }
            var lines = new List<string> { "Time,Level,Message,Exception" };
            lines.AddRange(allData.Select(x => $"{x.Timestamp:yyyy-MM-dd HH:mm:ss},{x.Level},\"{x.RenderedMessage?.Replace("\"", "\"\"") ?? ""}\",\"{x.Exception?.Replace("\n", " ") ?? ""}\""));
            var path = $"Logs_Export_{DateTime.Now:yyyyMMddHHmmss}.csv";
            await File.WriteAllLinesAsync(path, lines, System.Text.Encoding.UTF8);
            MessageBox.Show($"Exported to {Path.GetFullPath(path)}");
        }

        //清理日志数据，删除30天前的日志记录，操作前会弹出确认对话框，删除完成后显示结果，并提示是否执行VACUUM来回收磁盘空间，最后刷新日志列表。
        [RelayCommand]
        private async Task CleanupAsync()
        {
            if (IsBusy) return;
            var result = MessageBox.Show("Delete all logs older than 30 days?", "Cleanup", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes) return;
            IsBusy = true;
            try
            {
                var deleted = await LogMaintenanceService.CleanupOldLogsAsync();
                var msg = deleted > 0 ? $"Deleted {deleted} old log entries." : "No old logs to delete.";
                MessageBox.Show(msg, "Result", MessageBoxButton.OK, MessageBoxImage.Information);
                if (deleted > 0)
                {
                    var vac = MessageBox.Show("Run VACUUM to reclaim disk space?\n\nWARNING: This locks the database.", "VACUUM", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (vac == MessageBoxResult.Yes) { await LogMaintenanceService.VacuumAsync(); MessageBox.Show("VACUUM complete."); }
                }
                PageIndex = 1;
                await LoadLogAsync();
            }
            catch (Exception ex) { LogService.Error("Cleanup failed", ex); MessageBox.Show($"Cleanup failed: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error); }
            finally { IsBusy = false; }
        }

        private async Task LoadLogAsync()
        {
            if (IsBusy) return;
            IsBusy = true;
            try
            {
                var query = BuilQuery();
                TotalCount = (int)await query.CountAsync();
                var data = await query.OrderByDescending(x => x.Timestamp).Page(PageIndex, pageSize).ToListAsync();
                Logs = new ObservableCollection<SystemLog>(data);
            }
            catch (Exception ex) { LogService.Error($"Failed to load logs: {ex}"); }
            finally { IsBusy = false; }
        }

        private FreeSql.ISelect<SystemLog> BuilQuery()
        {
            var query = DbProvider.Fsql.Select<SystemLog>();
            var start = StartDate.ToString("yyyy-MM-dd");
            var end = EndDate.ToString("yyyy-MM-dd HH:mm:ss");
            query = query.Where($"date(\"Timestamp\") >= date('{start}') AND date(\"Timestamp\") <= date('{end}')");
            if (!string.IsNullOrEmpty(SearchText)) query = query.Where(x => x.RenderedMessage.Contains(SearchText));
            if (SelectedLogLevel != "All" && !string.IsNullOrEmpty(SelectedLogLevel)) query = query.Where(x => x.RenderedMessage.Contains(SelectedLogLevel));
            return query;
        }
    }
}
