using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

//日志服务类，负责提供统一的日志记录接口，封装了Serilog库的功能，方便在应用程序的各个部分进行日志记录，并且可以根据需要调整日志级别和输出方式。
namespace SmartFillMonitor.Service.Logs
{
    internal class LogService
    {
        public static void Info(string message) => Log.Information(message);
        public static void Warn(string message) => Log.Warning(message);
        public static void Debug(string message) => Log.Debug(message);
        public static void Varbose(string message) => Log.Verbose(message);
        public static void Fatal(string message) => Log.Fatal(message);
        public static void Fatal(string message, Exception? ex) => Log.Fatal(ex, message);
        public static void Error(string message, Exception? ex = null) => Log.Error(ex, message);
    }
}
