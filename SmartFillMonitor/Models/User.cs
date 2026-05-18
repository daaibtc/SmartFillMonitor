using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FreeSql.DataAnnotations;

//用户表
namespace SmartFillMonitor.Models
{
    [Table(Name = "Users")]
    [Index( "IX_Users_UserName","UserName", true)]//为UserName字段创建唯一索引，确保用户名唯一
     
    public class User
    {
        [Column(IsPrimary = true, IsIdentity = true)]
        public int Id { get; set; }//主键，自增

        [Column(StringLength = 50, IsNullable = false)]
        public string UserName { get; set; }//用户名，唯一且不能为空
        [Column(StringLength = 50)]
        public string DisplayName { get; set; }//显示名称


        [Column(StringLength = 50)]
        public string PasswordHash { get; set; }//密码哈希值

        public Role  Role { get; set; } // 用户角色

        public bool IsDisabled { get; set; } = false;//是否禁用

        public DateTime CreatedAt { get; set; } = DateTime.Now;//创建时间 
        public DateTime? LastLoginTime { get; set; } = DateTime.Now;//登录时间 

        
        //方便Ui绑定，不映射到数据库
        [Column(IsIgnore = true)]
        public string RoleName=> Role switch
        { Role.Admin => "管理员",
          Role.Engineer => "工程师",
          Role.Operator => "操作员",
          _ => "未知角色"
        };
    } 
    public enum Role
    {
        [System.ComponentModel.Description("管理员")]
        Admin = 0,
        [System.ComponentModel.Description("工程师")]
        Engineer = 1,
        [System.ComponentModel.Description("操作员")]
        Operator = 2
    }
}

