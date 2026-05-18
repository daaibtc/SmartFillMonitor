using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

//数据库提供者，负责提供全局可访问的数据库实例，并且确保数据库连接的线程安全和性能优化
namespace SmartFillMonitor.Service
{
    public static class DbProvider
    {
        private static readonly object _lock = new object();//确保线程安全

        public static IFreeSql Fsql { get; private set; }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="connectionString">数据库的连接字符串</param>
        /// <param name="data">数据库的连接类型</param>
        public static void Initialize(string connectionString, FreeSql.DataType data = FreeSql.DataType.Sqlite)
        {
            //如果已经初始化过了，直接跳过，避免每次调用都要进入耗时的 lock 块
            if (Fsql!=null) return;
            lock(_lock)
            {
                //防止两个线程同时通过了第一层检查，其中一个拿到锁完成初始化后，第二个线程进去又初始化一遍
                if (Fsql != null) return;
                Fsql = new FreeSql.FreeSqlBuilder()
                    //指定数据库类型为 SQLite，并传入连接字符串
                    .UseConnectionString(data, connectionString)
                    //开启连接池
                    .UseAdoConnectionPool(true)
                    //监控数据库命令对象
                    .UseMonitorCommand(
                    cmd =>
                    {
                        //sql执行前触发

                    },
                    (cmd, tracelog) =>
                    {
                        //将实际运行的 SQL 语句 和 执行耗时（tracelog） 打印到控制台
                        Console.WriteLine($"[SQL]{cmd.CommandText}\r\n ->{tracelog}");
                    }
                    )
                    .UseAutoSyncStructure(true)
                    .UseLazyLoading(false)//关闭懒加载
                    .Build();
                
            }
        }
    }
}
