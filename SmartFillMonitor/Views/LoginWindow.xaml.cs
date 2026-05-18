using Serilog;
using SmartFillMonitor.Models;
using SmartFillMonitor.Service;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

//登录窗口类，负责显示登录界面并处理用户的登录操作。通过与用户服务进行交互，实现用户的认证和登录状态管理。
namespace SmartFillMonitor.Views
{
    /// <summary>
    /// LoginWindow.xaml 的交互逻辑
    /// </summary>
    public partial class LoginWindow : Window
    {
        public LoginWindow()
        {
            InitializeComponent();

            // 在窗口加载时执行异步操作
            Loaded += async(s, e) =>
            {
                await LoadUserAsync();//加载用户列表到用户名组合框
                if (PasswordBox!=null)
                {
                    PasswordBox.Focus();//将焦点设置到密码框，方便用户直接输入密码
                }
            };
            KeyDown += LoginWindow_KeyDown;//注册键盘事件处理程序，监听用户按下Enter键或Escape键来触发登录或取消操作

        }

        //处理键盘事件的方法，根据用户按下的键来执行相应的操作。如果用户按下Enter键，则调用Login_Click方法来执行登录操作；如果用户按下Escape键，则调用Cancel_Click方法来执行取消操作，并将事件标记为已处理，防止事件继续传播。
        private void LoginWindow_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                Login_Click(this, new RoutedEventArgs());
            }else if (e.Key == Key.Escape)
            {
                Cancel_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }

        }

        private async Task LoadUserAsync()
        {
            try
            {
                List<User> users =await UserService.GetAllUsersAsync();//从用户服务获取所有用户列表
                UserNameComBox.ItemsSource = users;//将用户列表绑定到用户名组合框
                if (users != null && users.Count > 0)//如果用户列表不为空
                {
                    UserNameComBox.SelectedIndex = 0;//默认选择第一个用户
                }
            }
            catch (Exception ex)
            {

                
            }
        }

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            // 允许用户通过拖动窗口来移动它
            if (e.ChangedButton==MouseButton.Left)
            {
                this.DragMove();//调用窗口的拖动方法
            }
        }

        private async void Login_Click(object sender, RoutedEventArgs e)
        {
            //判断用户名和密码不为空
            var user = (UserNameComBox.SelectedValue as string) ?? string.Empty;//获取密码框中的密码
            var password = PasswordBox.Password ?? string.Empty;//获取用户名框中的用户名
            if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("用户名或密码不能为空！");
                return;
            }
            IsEnabled = true;//禁用登录按钮，防止重复点击
            try
            {
                var ok = await UserService.AuthenticateAsync(user, password);//调用用户服务进行认证
                if (ok)
                {
                    DialogResult = true;//设置对话框结果为成功
                     Close();                   
                } else {
                    MessageBox.Show("用户名或密码错误！", "登录失败", MessageBoxButton.OK, MessageBoxImage.Error);//显示错误消息
                    PasswordBox.Clear();//清空密码框
                    PasswordBox.Focus();//将焦点设置到密码框
                }
            }
            catch (Exception)
            {

                IsEnabled = false;
            }
            finally
            {
                IsEnabled = true;//重新启用登录按钮
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult=false;//设置对话框结果为取消
            Close();//关闭窗口
        }
    }
}
