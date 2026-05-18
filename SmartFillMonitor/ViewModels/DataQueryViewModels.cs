using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using SmartFillMonitor.Models;
using SmartFillMonitor.Service;
using SmartFillMonitor.Service.Logs;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

//数据查询视图模型，负责管理数据查询页面上的数据和与视图的交互逻辑
namespace SmartFillMonitor.ViewModels
{
    public partial class DataQueryViewModels : ObservableObject
    {
        [ObservableProperty]
        private ObservableCollection<ProductionRecord> records = new();//查询结果列表

        [ObservableProperty]
        private ProductionRecord? selectedRecord;//当前选中的记录

        [ObservableProperty]
        private DateTime? startDate = DateTime.Today.AddDays(-7);//默认查询最近7天的数据

        [ObservableProperty]
        private DateTime? endDate = DateTime.Today;//默认查询到今天的数据

        public DataQueryViewModels()
        {


        }

         




        [RelayCommand]//查询
        private async Task QueryAsync()
        {
            var start = StartDate ?? DateTime.Today.AddDays(-7);
            var end = EndDate ?? DateTime.Today;
            var endInclusive = end.AddDays(1).AddMicroseconds(-1);
            var list = await DataService.QueryProductionRecordAsync(start, endInclusive);
            Records.Clear();
            foreach (var r in list.OrderByDescending(r => r.Time))
            {
                Records.Add(r);

            }

        }
        [RelayCommand]
        //导出到表格
        private async Task ExportAsync()
        {
            if (Records == null || Records.Count == 0) return;

            var dlg = new SaveFileDialog
            {
                Filter = "CSV 文件|*.csv",
                FileName = $"ProductionRecord_{DateTime.Now:yyyy-MM-dd_HHmmss}.csv"
            };
            if (dlg.ShowDialog() != true) return;
            
            try
            {
                await DataService.ExportToCsvAsync(Records.ToList(), dlg.FileName);//调用数据服务的导出方法，将当前查询结果导出到用户指定的文件路径
                 LogService.Info($"成功导出生产记录到 {dlg.FileName}");

            }
            catch (Exception ex)
            {

                LogService.Error($"导出生产记录失败",ex);
            }
        }
    }
}
