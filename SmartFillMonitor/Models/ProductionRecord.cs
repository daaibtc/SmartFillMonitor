using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using FreeSql.DataAnnotations;

//生产记录表
namespace SmartFillMonitor.Models
{
    [Table(Name = "ProductionRecords")]
    public class ProductionRecord
    {
        //ID自增
        [Column(IsPrimary = true, IsIdentity = true)]
        public long Id { get; set; }//主键

        public DateTime Time { get; set; } = DateTime.Now;//时间戳

        //批次号
        [Column(StringLength = 50)]
        public string? BatchNo { get; set; }

        public double SettingTemp { get; set; }//设定温度

        public double ActualTemp { get; set; }//实际温度

        public double FillWeight { get; set; } //罐装的容量

        public int ActualCount { get; set; }//当前累计产量
        public int TargeCount { get; set; }//目标产量

        public bool IsNg { get; set; }//是否NG

        //NG的原因
        [Column(StringLength = 50)]
        public string? NgReason { get; set; }

        public double CycleTime { get; set; }//单产品花费的时间


        [Column(StringLength =100)]
        public string? Operator { get; set; }//操作员
    }
}
