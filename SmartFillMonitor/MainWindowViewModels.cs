    using CommunityToolkit.Mvvm.ComponentModel;
    using CommunityToolkit.Mvvm.Input;
    using Microsoft.Extensions.DependencyInjection;
    using SmartFillMonitor.Models;
    using SmartFillMonitor.Service;
    using SmartFillMonitor.ViewModels;
    using SmartFillMonitor.Views;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Threading.Tasks;
    using System.Windows;
    using System.Windows.Media.Media3D;
    using System.Windows.Threading;

    namespace SmartFillMonitor
    {
        //为了能让自动生成的代码并入你的类，ViewModel 必须声明为 partial
        public partial class MainWindowViewModels : ObservableObject
        {
            [ObservableProperty]
            private object mainContent;

            [ObservableProperty]
            private string currentBatchNo;//当前批次号

            [ObservableProperty]
            private bool isPlcConnected;//PLC连接状态

            [ObservableProperty]
            private bool isAdmin;//是否管理员

            [ObservableProperty]
            private bool isUserLoggedIn;//用户登录状态

            [ObservableProperty]
            private LightState indicatorState;//指示灯状态

            [ObservableProperty]
            private string currentUserDisplayName;//当前用户显示名称


            private readonly IServiceProvider _serviceProvider;
            private readonly MachineUiStateService _machineUiStateService;
            private readonly DispatcherTimer _timer;
            [ObservableProperty]
            private string currentTime;//当前时间

            public MainWindowViewModels(IServiceProvider serviceProvider)
            {

                _serviceProvider = serviceProvider;
                _machineUiStateService = _serviceProvider.GetRequiredService<MachineUiStateService>();
                CurrentBatchNo = "暂无批次";
                CurrentUserDisplayName = "未登录";
                IndicatorState = _machineUiStateService.IndicatorState;
                //订阅PLC连接状态变化事件
                PlcService.ConnectionChanged += (s, e) =>
                {
                    IsPlcConnected = e;
                };
                PlcService.DataReceived += PlcService_DataReceived;
                _machineUiStateService.PropertyChanged += MachineUiStateService_PropertyChanged;

                UserService.LoginStateChanged += user =>
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        UpdateUser(user);
                    });
                };
                UpdateUser(UserService.CurrentUser);//初始化用户状态

                _timer = new DispatcherTimer();

                // 设置时间间隔
                _timer.Interval = TimeSpan.FromSeconds(1);

                // 注册 Tick 事件
                _timer.Tick += OnTimerTick;

                //启动
                _timer.Start();
                this.mainContent = mainContent;

                Navigate("DashBoard");
            }

            /// <summary>
            /// 同步全局设备界面状态到主窗口顶部区域。
            /// </summary>
            private void MachineUiStateService_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
            {
                if (e.PropertyName == nameof(MachineUiStateService.IndicatorState))
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        IndicatorState = _machineUiStateService.IndicatorState;
                    });
                }
            }

            private void UpdateUser(User? user)
            {
                if (user == null)
                {
                    CurrentUserDisplayName = "未登录";
                    IsUserLoggedIn = false;
                    IsAdmin = false;

                }
                else
                {
                    CurrentUserDisplayName = string.IsNullOrWhiteSpace(user.DisplayName) ? user.UserName : user.DisplayName;
                    IsUserLoggedIn = true;
                    IsAdmin = user.Role == Role.Admin;

                }
            }

            private void PlcService_DataReceived(object? sender, DeviceState e)
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    CurrentBatchNo = string.IsNullOrWhiteSpace(e.BarCode) ? "暂无批次" : e.BarCode;
                });
            }
        //每秒更新一次当前时间
        private void OnTimerTick(object sender, EventArgs e)
            {
                CurrentTime = DateTime.Now.ToString("yyyy--MM--dd HH:mm:ss");

            }
        //使用RelayCommand特性自动生成命令方法
        [RelayCommand]
            private void Navigate(string? destination)
            {
                if (string.IsNullOrWhiteSpace(destination))
                    return;
                switch (destination)//根据传入的目的地参数切换不同的视图模型
            {
                    case "DashBoard":
                        MainContent = _serviceProvider.GetRequiredService<DashBoardViewModels>();
                        break;
                    case "Logs":
                        MainContent = _serviceProvider.GetRequiredService<LogsViewModels>();
                        break;
                    case "DataQuery":
                        MainContent = _serviceProvider.GetRequiredService<DataQueryViewModels>();
                        break;
                    case "Alarm":
                        MainContent = _serviceProvider.GetRequiredService<AlarmViewModels>();
                        break;
                    case "Settings":
                        MainContent = _serviceProvider.GetRequiredService<SettingViewModels>();
                        break;
                    default:
                        break;
                }
            }
            [RelayCommand]
            private void Login()
            {
                var loginWindow = new LoginWindow()
                {
                    Owner = Application.Current.MainWindow//设置登录窗口的所有者为主窗口
                };
                loginWindow.WindowStartupLocation = WindowStartupLocation.CenterOwner;//让登录窗口在主窗口中心显示
                loginWindow.ShowDialog();
                UpdateUser(UserService.CurrentUser);//登录后更新用户状态


            }
        //退出命令，弹出确认对话框，如果用户选择是，则关闭应用程序
        [RelayCommand]
            private void ExecuteExit()
            {
                var result = MessageBox.Show("确定要退出吗？", "退出确认", MessageBoxButton.YesNo);
                if (result == MessageBoxResult.Yes)
                {
                    Application.Current.Shutdown();
                }
            }
        }
    }
