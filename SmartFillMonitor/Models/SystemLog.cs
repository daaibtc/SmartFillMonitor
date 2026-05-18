using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FreeSql.DataAnnotations;

//系统日志表
namespace SmartFillMonitor.Models
{
    [Table(Name = "SystemLogs")]
     public class SystemLog
    {
        [Column(Name = "Id", IsPrimary = true, IsIdentity = true)]
        public int Id { get; set; }

        [Column(Name = "Timestamp")]
        public DateTime Timestamp { get; set; }

        [Column(Name = "Level", StringLength = 50)]
        public string Level {  get; set; }


        [Column(Name = "Exception", StringLength = 10000)]
        public string Exception {  get; set; }


        [Column(Name = "RenderedMessage", StringLength = 50)]
        public string RenderedMessage {  get; set; }


        [Column(Name = "Properties", StringLength = 50)]
        public string Properties {  get; set; }
    }
}
