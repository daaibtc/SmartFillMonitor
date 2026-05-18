using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Events;
using SmartFillMonitor.Service;
using SmartFillMonitor.Service.Logs;
using SmartFillMonitor.ViewModels;
using SmartFillMonitor.Views;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// 应用程序入口，负责应用程序的启动和全局异常处理，以及依赖注入的配置
namespace SmartFillMonitor
{
    public partial class App : Application
    {
        public static RichTextBox LogView = new RichTextBox()//日志显示控件
        {
            IsReadOnly = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Visible,//启用垂直滚动条
            Background = Brushes.Black,
            Foreground = Brushes.White,
            FontFamily = new FontFamily("Consolas"),

        };
        private const string logTemplate = "[{Timestamp:yyyy-MM-dd HH=mm-ss-fff} {Level:u3}] {Message:lj}{NewLine}{Exception}";
        private const string LogPath = "logs/log-.txt";
        private const string DbFilePath = "SmartFillMonitor.db";
        private const string DbConnectionString = "Data Source=SmartFillMonitor.db";

        //全局服务提供器，供应用程序各个部分使用
        public IServiceProvider ServiceProvider { get; private set; }
        override protected async void OnStartup(StartupEventArgs e)
        {

            base.OnStartup(e);
            SerExcptionHandling();
            CoifingLogging();
            try
            {
                var services = new ServiceCollection();
                ConfigureServices(services);
                ServiceProvider = services.BuildServiceProvider();

                await InitialCoreServiceAsync();
                await InitialLoginFoloAsync();

                LogService.Debug($"Initializing PLC Service...");
                var plcSetting = await ConfigService.LoadSettingsAsync();
                await PlcService.Initialize(plcSetting);
            }
            catch (Exception ex)
            {
                LogService.Fatal($"应用程序启动失败:{0}", ex);
                MessageBox.Show($"应用程序启动失败:{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(-1);
            }

        }

        private void SerExcptionHandling()
        {
            DispatcherUnhandledException += (s, e) =>
             {
                 LogService.Fatal($"未处理的UI线程异常:{0}", e.Exception);
                 MessageBox.Show($"发生未处理的错误:{e.Exception.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                 e.Handled = true;
             };
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                var ex = e.ExceptionObject as Exception;
                LogService.Fatal($"未处理的非UI线程异常:{0}", ex);
                MessageBox.Show($"非UI线程发生未处理的错误:{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
               

            };
            TaskScheduler.UnobservedTaskException += (s, e) =>
            {
                LogService.Fatal($"未观察到的Task异常:{0}", e.Exception);
                MessageBox.Show($"发生未观察到的错误:{e.Exception.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                e.SetObserved();
            };
        }

        //应用程序退出时关闭日志记录器，确保所有日志都被正确写入
        protected override void OnExit(ExitEventArgs e)
        {
            Log.CloseAndFlush();
            base.OnExit(e);
        }
        //初始化核心服务，包括数据库和用户服务，如果初始化失败则记录错误日志
        private async Task InitialCoreServiceAsync()
        {
            try
            {

                LogService.Debug($"Initializing Database...");
                DbProvider.Initialize(DbConnectionString);

                await UserService.InitializeAsync();
                LogService.Info($"初始化已成功完成");

            }
            catch (Exception ex)
            {
                LogService.Error($"数据库初始化失败，程序即将退出！{ex.Message}");
            }
        }

        //显示登录窗口，如果登录成功则显示主窗口，否则退出应用程序
        private async Task InitialLoginFoloAsync()
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var loginWindow = new LoginWindow
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            bool? dialogResult = loginWindow.ShowDialog();
            if (dialogResult == true)
            {
                LogService.Info($"登录成功,启动主窗口");
                var mainVM = ServiceProvider.GetRequiredService<MainWindowViewModels>();
                var mainWindow = new MainWindow
                {
                    DataContext = mainVM,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen
                };
                Current.MainWindow = mainWindow;
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                mainWindow.Show();
            }
            else
            {
               
                Shutdown();
            }
        }
   
        //配置Serilog日志记录器，设置日志级别、输出格式和输出目标，包括RichTextBox、控制台、文件和SQLite数据库
        private void CoifingLogging()
        {
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()

                .Enrich.WithThreadId()

                .WriteTo.RichTextBox(LogView, outputTemplate: logTemplate)

                .WriteTo.Console(outputTemplate: logTemplate)

                .WriteTo.File(LogPath, rollingInterval: RollingInterval.Day, outputTemplate: logTemplate, shared: true)

                .WriteTo.SQLite(DbFilePath, tableName: "SystemLogs", storeTimestampInUtc: false, restrictedToMinimumLevel: LogEventLevel.Warning)
                .CreateLogger();
        }

        //配置依赖注入，将应用程序需要的服务和视图模型注册到服务集合中，以便在应用程序中通过构造函数注入使用
    
        private void ConfigureServices(IServiceCollection services)

        {
            services.AddSingleton<MachineUiStateService>();
            services.AddSingleton<AlarmViewModels>();
            services.AddSingleton<DashBoardViewModels>();
            services.AddSingleton<DataQueryViewModels>();
            services.AddSingleton<LogsViewModels>();
            services.AddSingleton<SettingViewModels>();
            services.AddSingleton<MainWindowViewModels>();
        }
 

    }
}

