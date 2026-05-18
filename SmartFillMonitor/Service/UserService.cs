using SmartFillMonitor.Models;
using SmartFillMonitor.Service.Logs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
//用户服务类，负责管理系统的用户信息和权限控制，提供用户的认证、授权、创建等功能。
namespace SmartFillMonitor.Service
{
    public static class UserService
    {
        private const string StaticSalt = "MySuperSecretSalt--2026!@#"; // 固定盐值，实际应用中应更复杂,用于增强密码安全性，防止彩虹表攻击
        public static event Action<User?>? LoginStateChanged;//登录状态改变事件，订阅者可以在用户登录或注销时接收通知，更新UI界面或执行相关操作
        private static User? _CurrentUser;//当前登录用户，程序运行期间保持在内存中，方便访问用户信息和权限控制


        //获取或设置当前登录用户。当设置新用户时，如果与当前用户不同，则更新当前用户并触发登录状态改变事件，通知订阅者进行相应处理。
        public static User? CurrentUser
        {
            get => _CurrentUser;
            set
            {
               
                if (_CurrentUser != value)
                {
                    _CurrentUser = value;
                    LoginStateChanged?.Invoke(_CurrentUser);
                   
                }

            }
        }
        /// <summary>
        /// 启动时默认初始化用户，只调用一次。
        /// </summary>
        /// <returns></returns>
        public static async Task InitializeAsync()
        {
            try
            {
                bool hasUser = await DbProvider.Fsql.Select<User>().AnyAsync();//检查数据库中是否已经存在用户记录，如果没有，则创建默认用户
                if (!hasUser)
                {
                    var now = DateTime.Now;
                    var user = new List<User>
                    {
                    new User
                    {
                        UserName = "admin",
                        DisplayName = "管理员",
                        PasswordHash = HashPassword("admin"),
                        Role = Role.Admin,
                        CreatedAt = now,
                    },new User
                    {
                        UserName = "engineer",
                        DisplayName = "工程师",
                        PasswordHash = HashPassword("engineer"),
                        Role = Role.Engineer,
                        CreatedAt = now,
                    },
                    };
                    var affrows = await DbProvider.Fsql.Insert(user).ExecuteAffrowsAsync();
                    if (affrows == 2)
                    {
                        LogService.Info($" 系统初始化，创建默认用户成功");
                    }else
                    {  
                        throw new Exception($" 系统初始化，创建默认用户失败");
                    }
                }
            }
            catch (Exception ex)
            {

                LogService.Error($" 初始化用户失败", ex);
            }
        }

        /// <summary>
        /// 验证用户名和密码是否正确。首先根据用户名查询用户记录，如果找到用户，则将输入的密码进行哈希处理，并与数据库中存储的密码哈希值进行比较。如果匹配，则认证成功，返回true；否则返回false。
        /// </summary>
        /// <param name="username"></param>
        /// <param name="password"></param>
        /// <returns></returns>
        public static async Task<bool> AuthenticateAsync(string username, string password)
        {
            //判断输入的用户名和密码是否为null或空字符串
            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password)) return false;

            try
            {
                var user = await DbProvider.Fsql.Select<User>()//根据用户名查询用户记录
                    .Where(u => u.UserName == username)
                    .FirstAsync();
                if (user == null)
                {
                    LogService.Warn($"用户登录验证失败，用户名不存在: {username}");
                    return false;
                }

                var inputHash = HashPassword(password);
                bool isValid = string.Equals(user.PasswordHash, inputHash, StringComparison.Ordinal);//使用Ordinal比较，确保哈希值完全匹配
                if (isValid)
                {
                    user.LastLoginTime = DateTime.Now;
                    await DbProvider.Fsql.Update<User>()
                        .Set(u => u.LastLoginTime, user.LastLoginTime)
                        .Where(u => u.Id == user.Id)
                        .ExecuteAffrowsAsync();
                    CurrentUser = user;//把传入的user改当前登录用户，登录成功。设置当前用户并触发登录状态改变事件
                    LogService.Info($"用户登录验证成功: {username}");
                   
                }
                else
                {
                    LogService.Warn($"用户登录验证失败，密码错误: {username}");
                    
                }
                return isValid;
            }
            catch (Exception ex)
            {

                LogService.Error($"用户登录验证失败", ex);
                return false;
            }
        }

        /// 注销登录。首先检查是否有当前用户，如果有，则记录日志，设置当前用户为null。
        public static Task LogoutAsync()
        {
            if (CurrentUser != null)
            {
                LogService.Info($"用户退出登录: {CurrentUser.UserName}");
                CurrentUser= null;//把当前用户改为null，注销登录。设置当前用户并触发登录状态改变事件
               
            }
            return Task.CompletedTask;//如果没有当前用户，则直接完成任务，不执行任何操作

        }

        //创建新用户。首先验证输入的用户名和密码是否有效，如果无效则抛出异常。然后检查数据库中是否已经存在相同用户名的用户，如果存在则抛出异常。最后创建新的用户对象，设置属性，并将其保存到数据库中。
        public static async Task CreateUserAsync(string username, string password, Role role,string DisplayName)
        {
            username = username?.Trim() ?? string.Empty;
            DisplayName = DisplayName?.Trim() ?? string.Empty;

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                throw new ArgumentException("用户名和密码不能为空");
            }
            bool exists = await DbProvider.Fsql.Select<User>()//检查数据库中是否已经存在相同用户名的用户
                .Where(u => u.UserName == username) 
                .AnyAsync();
            if (exists) throw new ArgumentException($"用户名已存在: {username}");
            //创建新用户
            var user = new User
            {
                UserName = username,
                DisplayName = DisplayName,
                PasswordHash = HashPassword(password),
                Role = role,
                CreatedAt = DateTime.Now,
            };
            await DbProvider.Fsql.Insert(user).ExecuteAffrowsAsync();//把新用户保存到数据库
            LogService.Info($"创建新用户成功: {username}");
        }

        /// <summary>
        ///重置密码。首先验证输入的用户名和新密码是否有效，如果无效则抛出异常。然后检查数据库中是否存在该用户，如果不存在则抛出异常。最后将新密码进行哈希处理，并更新数据库中的密码哈希值。
        /// </summary>
        /// <param name="username"></param>
        /// <param name="newPassword"></param>
        /// <returns></returns>
        /// <exception cref="ArgumentException"></exception>
        public static async Task ResetPasswordAsync(string username, string newPassword)
        {
            username = username?.Trim() ?? string.Empty;//去除输入的用户名和新密码的前后空格，如果输入为null则转换为empty字符串

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(newPassword))
            {
                throw new ArgumentException("用户名和新密码不能为空");
            }

            try
            {
                //检查数据库中是否存在该用户
                var exists = await DbProvider.Fsql.Select<User>()
                    .Where(u => u.UserName == username)
                    .AnyAsync();

                if (!exists)
                {
                    throw new ArgumentException($"用户不存在: {username}");
                }

                //获取用户记录，更新密码哈希值，并保存到数据库
                var user = await DbProvider.Fsql.Select<User>()
                    .Where(u => u.UserName == username)
                    .FirstAsync();

                user.PasswordHash = HashPassword(newPassword);//把新密码进行哈希处理，并更新数据库中的密码哈希值
                await DbProvider.Fsql.Update<User>()
                    .Set(u => u.PasswordHash, user.PasswordHash)
                    .Where(u => u.Id == user.Id)
                    .ExecuteAffrowsAsync();

                LogService.Info($"管理员重置密码成功: {username}");
            }
            catch (Exception ex)
            {
                LogService.Error($"重置密码失败: {username}", ex);
                throw;
            }
        }

        //获取所有用户列表，并按照用户名排序返回。查询数据库中的用户记录，使用OrderBy方法按照UserName属性进行排序，然后转换为列表返回。
        public static async Task<List<User>> GetAllUsersAsync()
        {
            try
            {
                return await DbProvider.Fsql.Select<User>()
                    .OrderBy(u => u.UserName)
                    .ToListAsync();

            }
            catch (Exception ex)
            {

                LogService.Error($"获取用户列表失败", ex);
                throw;
            }
            
        }


        /// <summary>
        /// 对明文密码进行哈希处理，返回哈希值字符串。使用SHA256算法，并结合固定盐值增强安全性。
        /// </summary>
        /// <param name="v"></param>
        /// <returns></returns>
        private static string HashPassword(string v)
        {
            //判断输入的密码是否为null或空字符串
            if (string.IsNullOrEmpty(v)) return string.Empty;
                string raw = v+ StaticSalt;

            using var sha = SHA256.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(raw)); 

            //优化容量
            var sb = new StringBuilder(bytes.Length*2);

            foreach (var b in bytes)
            {
                sb.Append(b.ToString("x2"));
            }
            return sb.ToString();


        }

    }
}
