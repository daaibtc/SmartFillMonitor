using Microsoft.Extensions.DependencyInjection;
using SmartFillMonitor.ViewModels;
using System;
using System.Windows;
using System.Windows.Controls;

namespace SmartFillMonitor.Views
{
    /// <summary>
    /// 设置页交互逻辑
    /// </summary>
    public partial class SettingView : UserControl
    {
        public SettingView()
        {
            InitializeComponent();

            var app = Application.Current as App;
            if (app?.ServiceProvider != null)
            {
                DataContext = app.ServiceProvider.GetRequiredService<SettingViewModels>();
            }
        }

        private async void CreateUser_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not SettingViewModels vm)
            {
                return;
            }

            vm.NewUserPassword = NewUserPasswordBox.Password;

            try
            {
                await vm.CreateUserAsync();
                NewUserPasswordBox.Clear();
                MessageBox.Show("账号创建成功。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "创建账号失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void ResetPassword_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not SettingViewModels vm)
            {
                return;
            }

            vm.ResetPasswordValue = ResetPasswordBox.Password;

            try
            {
                await vm.ResetSelectedUserPasswordAsync();
                ResetPasswordBox.Clear();
                MessageBox.Show("密码重置成功。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "重置密码失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
