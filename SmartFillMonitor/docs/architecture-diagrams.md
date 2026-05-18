# SmartFillMonitor 项目图

下面三张图基于当前代码结构整理，适合直接放到项目说明文档里。

## 1. UI 导航图

```mermaid
flowchart TD
    A["App 启动"] --> B["初始化核心服务<br/>DbProvider / UserService / ConfigService"]
    B --> C["LoginWindow"]

    C -->|登录成功| D["MainWindow"]
    C -->|取消登录或关闭窗口| X["Application Shutdown"]

    D --> N["默认加载 DashBoardView"]
    D --> L["顶部 登录 按钮"]
    L --> C2["再次打开 LoginWindow"]
    C2 -->|成功| D
    C2 -->|取消| D

    D --> M["左侧 NavigationBar"]
    M --> P1["DashBoardView<br/>主页监控"]
    M --> P2["LogsView<br/>运行日志"]
    M --> P3["DataQueryView<br/>数据查询"]
    M --> P4["AlarmView<br/>报警管理"]
    M --> P5["SettingView<br/>系统设置"]

    P5 -. 仅管理员可见 .-> D
```

## 2. ER 图（实体关系图）

说明：当前数据库表之间没有显式外键，下面画的是“物理表 + 逻辑关联”。

```mermaid
erDiagram
    USERS {
        int Id PK
        string UserName UK
        string DisplayName
        string PasswordHash
        int Role
        bool IsDisabled
        datetime CreatedAt
        datetime LastLoginTime
    }

    PRODUCTION_RECORDS {
        long Id PK
        datetime Time
        string BatchNo
        double SettingTemp
        double ActualTemp
        double FillWeight
        int ActualCount
        int TargeCount
        bool IsNg
        string NgReason
        double CycleTime
        string Operator
    }

    ALARM_RECORD {
        long Id PK
        int alarmCode
        int alarmLevel
        datetime StartTime
        datetime EndTime
        double Duration
        bool IsActive
        bool IsAcknowledged
        datetime AckTime
        string AckUser
        string DynamicMessage
        string Description
    }

    SYSTEM_LOGS {
        int Id PK
        datetime Timestamp
        string Level
        string Exception
        string RenderedMessage
        string Properties
    }

    USERS ||--o{ PRODUCTION_RECORDS : "Operator -> UserName（逻辑关联）"
    USERS ||--o{ ALARM_RECORD : "AckUser -> UserName（逻辑关联）"
```

## 3. 登录时序图

```mermaid
sequenceDiagram
    actor U as 用户
    participant LW as LoginWindow
    participant US as UserService
    participant DB as DbProvider / SQLite
    participant MWVM as MainWindowViewModels
    participant MW as MainWindow

    U->>LW: 打开登录窗口
    LW->>US: GetAllUsersAsync()
    US->>DB: 查询 Users
    DB-->>US: 用户列表
    US-->>LW: 绑定下拉框用户名

    U->>LW: 选择用户名并输入密码
    U->>LW: 点击登录 / Enter
    LW->>US: AuthenticateAsync(username, password)
    US->>DB: 按 UserName 查询用户
    DB-->>US: 返回用户记录
    US->>US: HashPassword(password)

    alt 密码正确
        US->>US: CurrentUser = user
        US-->>MWVM: 触发 LoginStateChanged
        MWVM->>MWVM: UpdataUser(user)
        US-->>LW: true
        LW-->>LW: DialogResult = true, Close()
        LW-->>MW: 登录成功后显示主窗口
    else 密码错误
        US-->>LW: false
        LW-->>U: 提示“用户名或密码错误”
        LW-->>LW: 清空密码框并重新聚焦
    end
```

## 备注

- `DeviceSetting` 当前走 `device_settings.json`，不是数据库表，所以没有放进 ER 图。
- `ProductionRecord.Operator` 和 `AlarmRecord.AckUser` 现在是字符串字段，与 `Users.UserName` 属于逻辑关联，不是数据库外键。
