using CsvHelper;
using SmartFillMonitor.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

//数据服务类，负责与数据库交互，提供数据的增删改查功能，以及数据导出功能
namespace SmartFillMonitor.Service
{
    
    public static class DataService
    {
        public static  async Task SaveProductionRecordAsync(ProductionRecord record)
        {
            await DbProvider.Fsql.Insert(record).ExecuteAffrowsAsync();//插入数据库

        }
        
        public static  async Task<List<ProductionRecord>> QueryProductionRecordAsync(DateTime start,DateTime end)
        {
           return  await DbProvider.Fsql.Select<ProductionRecord>()
                .Where(r=>r.Time>=start &&r.Time<=end)//根据时间范围筛选记录
                .ToListAsync(); 

        }
        //导出Csv
        public static async Task ExportToCsvAsync(List<ProductionRecord> records,string filePath)
        {
            await using var writer = new StreamWriter(filePath);//创建一个StreamWriter对象，用于写入文件
            await using var csv = new CsvWriter(writer,CultureInfo.InvariantCulture);//创建一个CsvWriter对象，指定使用不变文化
            await csv.WriteRecordsAsync(records);//将记录写入CSV文件
        }
    }
}
