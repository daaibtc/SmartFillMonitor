using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartFillMonitor.Models;
using SmartFillMonitor.Service;
using SmartFillMonitor.Service.Logs;
using System;
using System.Collections.ObjectModel;
using System.IO.Ports;
using System.Linq;
using System.Threading.Tasks;

namespace SmartFillMonitor.ViewModels
{
    /// <summary>
    /// 设置页视图模型，负责串口配置、登录选项和管理员用户管理。
    /// </summary>
    public partial class SettingViewModels : ObservableObject
    {
        public ObservableCollection<string> PortNameList { get; } = new();

        public ObservableCollection<int> BaudRate { get; } = new()
        {
            9600,
            19200,
            38400,
            57600,
            115200
        };

        public ObservableCollection<int> DataBitsOptions { get; } = new()
        {
            7,
            8
        };

        public ObservableCollection<string> StopBitsOptions { get; } = new()
        {
            "None",
            "One",
            "Two"
        };

        public ObservableCollection<string> ParityOptions { get; } = new()
        {
            "None",
            "Odd",
            "Even"
        };

        public ObservableCollection<Role> RoleOptions { get; } = new(Enum.GetValues<Role>());
        public ObservableCollection<User> ManagedUsers { get; } = new();

        [ObservableProperty]
        private string selectPortName = "COM3";

        [ObservableProperty]
        private int selectBaud = 9600;

        [ObservableProperty]
        private int selectDataBits = 8;

        [ObservableProperty]
        private string selectStopBits = "One";

        [ObservableProperty]
        private string selectParity = "None";

        [ObservableProperty]
        private bool autoContent = true;

        [ObservableProperty]
        private bool alarmSound = true;

        [ObservableProperty]
        private bool debugLogMode = false;

        [ObservableProperty]
        private User? selectedUser;

        [ObservableProperty]
        private string newUserName = string.Empty;

        [ObservableProperty]
        private string newDisplayName = string.Empty;

        [ObservableProperty]
        private string newUserPassword = string.Empty;

        [ObservableProperty]
        private Role newUserRole = Role.Operator;

        [ObservableProperty]
        private string resetPasswordValue = string.Empty;

        public SettingViewModels()
        {
            LoadSerialPorts();
            _ = LoadSettingAsync();
            _ = LoadUsersAsync();
        }

        private async Task LoadSettingAsync()
        {
            try
            {
                var ds = await ConfigService.LoadSettingsAsync();
                if (ds == null)
                {
                    return;
                }

                SelectPortName = ds.PortName;
                SelectBaud = ds.BaudRate;
                SelectDataBits = ds.DataBits;
                SelectStopBits = string.IsNullOrWhiteSpace(ds.StopBits) ? "One" : ds.StopBits;
                SelectParity = ds.Parity;
                AutoContent = ds.AutoContent;
                AlarmSound = ds.AlarmSound;
                DebugLogMode = ds.DebugLogMode;
            }
            catch (Exception ex)
            {
                LogService.Error($"加载默认设置失败，使用默认值，原因：{ex.Message}");
            }
        }

        private void LoadSerialPorts()
        {
            PortNameList.Clear();

            try
            {
                var ports = PlcService.getAvailablePorts() ?? SerialPort.GetPortNames();
                foreach (var port in ports)
                {
                    PortNameList.Add(port);
                }

                if (!string.IsNullOrEmpty(SelectPortName) && !PortNameList.Contains(SelectPortName))
                {
                    SelectPortName = PortNameList.Count > 0 ? PortNameList[0] : SelectPortName;
                }
            }
            catch (Exception ex)
            {
                LogService.Error($"获取串口列表失败：{ex.Message}");
                PortNameList.Clear();
            }
        }

        private async Task LoadUsersAsync()
        {
            try
            {
                var users = await UserService.GetAllUsersAsync();
                ManagedUsers.Clear();
                foreach (var user in users)
                {
                    ManagedUsers.Add(user);
                }

                SelectedUser = ManagedUsers.FirstOrDefault(u => SelectedUser != null && u.UserName == SelectedUser.UserName)
                    ?? ManagedUsers.FirstOrDefault();
            }
            catch (Exception ex)
            {
                LogService.Error($"加载用户列表失败：{ex.Message}", ex);
            }
        }

        private static void EnsureAdmin()
        {
            if (UserService.CurrentUser?.Role != Role.Admin)
            {
                throw new UnauthorizedAccessException("只有管理员可以管理账号。");
            }
        }

        [RelayCommand]
        private async Task SaveAsync()
        {
            try
            {
                var model = new DeviceSetting
                {
                    PortName = SelectPortName,
                    BaudRate = SelectBaud,
                    DataBits = SelectDataBits,
                    StopBits = SelectStopBits,
                    Parity = SelectParity,
                    AutoContent = AutoContent,
                    AlarmSound = AlarmSound,
                    DebugLogMode = DebugLogMode
                };

                await ConfigService.SaveSettingsAsync(model);
                LogService.Info("系统配置保存成功。");
            }
            catch (Exception ex)
            {
                LogService.Error($"保存配置失败：{ex.Message}", ex);
            }
        }

        public async Task CreateUserAsync()
        {
            EnsureAdmin();

            try
            {
                var username = (NewUserName ?? string.Empty).Trim();
                var displayName = (NewDisplayName ?? string.Empty).Trim();
                var password = NewUserPassword ?? string.Empty;

                await UserService.CreateUserAsync(username, password, NewUserRole, displayName);
                ClearCreateUserInputs();
                await LoadUsersAsync();
            }
            catch (Exception ex)
            {
                LogService.Error($"创建用户失败：{ex.Message}", ex);
                throw;
            }
        }

        public async Task ResetSelectedUserPasswordAsync()
        {
            EnsureAdmin();

            if (SelectedUser == null)
            {
                throw new ArgumentException("请先选择要重置密码的用户。");
            }

            try
            {
                var password = ResetPasswordValue ?? string.Empty;
                await UserService.ResetPasswordAsync(SelectedUser.UserName, password);
                ResetPasswordValue = string.Empty;
                await LoadUsersAsync();
            }
            catch (Exception ex)
            {
                LogService.Error($"重置密码失败：{ex.Message}", ex);
                throw;
            }
        }

        private void ClearCreateUserInputs()
        {
            NewUserName = string.Empty;
            NewDisplayName = string.Empty;
            NewUserPassword = string.Empty;
            NewUserRole = Role.Operator;
        }
    }
}
