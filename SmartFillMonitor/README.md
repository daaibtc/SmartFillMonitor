# SmartFillMonitor

## 智能灌装生产线监控系统

基于 WPF (.NET 8) 的桌面端工业监控应用，通过 Modbus RTU 协议与 PLC 实时通信，实现灌装生产线的数据采集、状态监控、报警管理和生产追溯。

---

## 功能概览

| 模块 | 功能 |
|------|------|
| **实时监控看板** | 产量进度、温度曲线、气压/液位、节拍时间、运行时长——一屏掌握整线状态 |
| **报警管理** | 多级报警（信息 → 警告 → 错误 → 致命），支持触发/恢复/人工确认，报警历史可追溯 |
| **生产数据** | 每件产品的温度、灌装量、NG 判定、批次号全量记录，按时间范围查询 |
| **数据导出** | 生产记录一键导出 CSV，对接 ERP/MES |
| **运行日志** | Serilog 多通道日志（文件滚动 + SQLite + 控制台 + WPF 富文本），Debug/Info/Warn/Error/Fatal 五级 |
| **用户管理** | 登录认证 + 管理员/操作员角色，支持密码修改 |
| **系统设置** | 串口参数配置、自动连接、报警音开关、调试模式 |

## 技术栈

```
.NET 8 WPF (Windows Desktop)
MVVM 架构 —— CommunityToolkit.Mvvm 8.2
DI 依赖注入 —— Microsoft.Extensions.DependencyInjection
UI 控件库 —— HandyControl 3.5
数据可视化 —— ScottPlot 5.1 (WPF)
ORM —— FreeSql + SQLite
日志 —— Serilog (Console / 滚动文件 / SQLite / WPF RichTextBox)
PLC 通信 —— NModbus4 + System.IO.Ports (Modbus RTU)
CSV 导出 —— CsvHelper
图形渲染 —— SkiaSharp
```

## 系统架构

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

### 数据库 ER 图

当前数据库表之间无显式外键，以下为物理表 + 逻辑关联：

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

## Modbus 寄存器映射

### Holding Registers（保持寄存器，功能码 03 读取）

| 地址 | 字段 | 说明 |
|---|---|---|
| 0 | ActualCount | 当前产量 |
| 1 | TargetCount | 目标产量 |
| 2 | CurrentTemp | 实时温度，界面值 = 寄存器值 / 100 |
| 3 | SettingTemp | 设定温度，界面值 = 寄存器值 / 100 |
| 4 | RunningTime | 运行时间，界面值 = 寄存器值 / 100 |
| 5 | CurrentCycleTime | 当前节拍，界面值 = 寄存器值 / 100 |
| 6 | StandardCycleTime | 标准节拍，界面值 = 寄存器值 / 100 |
| 7 | LiquidLevel | 液位，界面值 = 寄存器值 / 100 |
| 8 | ValueOpen | 阀门状态，`1=打开`，`0=关闭` |
| 9 | AirPressure | 气压，界面值 = 寄存器值 / 100 |
| 20 | IsRunning | 运行状态位，`1=运行中`，`0=非运行` |
| 21 | IsStopped | 停止/待机状态位，`1=已停止或待机`，`0=否` |
| 22 | IsResetting | 复位状态位，`1=复位中`，`0=否` |
| 23 | HasFault | 故障状态位，`1=故障`，`0=正常` |

条码区使用地址 `30 ~ 39` 共 10 个寄存器，每个寄存器存放两个 ASCII 字符，寄存器值为 0 时结束解析。

### Coil 线圈命令（功能码 05 写入）

| Coil 地址 | 命令 | 说明 |
|---|---|---|
| 1 | Start | 开始生产 |
| 2 | Stop | 停止生产 |
| 3 | Reset | 复位 |

> 地址映射定义在 `Models/ModbusConfigHelper.cs`，可按实际 PLC 协议调整。

## 快速开始

### 环境要求

- Windows 10 / 11 (x64)
- .NET 8 SDK
- Visual Studio 2022 或 JetBrains Rider

### 构建与运行

```bash
# 克隆仓库
git clone <repo-url>
cd SmartFillMonitor/SmartFillMonitor

# 还原依赖
dotnet restore

# 编译
dotnet build -c Release

# 运行
dotnet run
```

### 首次使用

1. 启动后进入登录界面，默认管理员账号 `admin` / `admin`
2. 进入设置页，选择正确的串口和波特率（默认 COM3 / 9600 / 8N1）
3. 开启自动连接，系统将自动连接 PLC 并开始轮询
4. 回到监控看板，实时数据开始刷新

> 如果没有物理 PLC，可以使用 Modbus Slave 模拟器（见下方模拟器联调），也可以在设置中关闭「自动连接」，系统将以离线模式运行。

### 模拟器联调

使用 Modbus Slave 等工具模拟 PLC 可验证完整通信链路：

1. 安装串口虚拟工具（如 Virtual Serial Port Driver）创建一对虚拟串口（如 COM2 ↔ COM3）
2. 在 Modbus Slave 中连接 COM2，配置为 Modbus RTU、9600、8N1
3. 启动 SmartFillMonitor，在设置页选择 COM3，开启自动连接
4. 按照寄存器映射表向模拟器写入数据，观察看板实时刷新

**开始生产**：设置地址 20=1, 21=0, 22=0, 23=0, 8=1 → 三色灯变绿，状态显示"运行中"

**停止生产**：设置地址 20=0, 21=1, 22=0, 23=0, 8=0 → 三色灯熄灭，状态显示"已就绪"

**故障报警**：设置地址 23=1 → 三色灯变红，状态显示"故障中"

> 详见 `docs/modbus-slave-simulator-map.md`

## 目录结构

```
SmartFillMonitor/
├── App.xaml(.cs)              # 应用启动、DI 容器、日志初始化
├── MainWindow.xaml(.cs)       # 主窗口外壳
├── MainWindowViewModels.cs    # 主导航与全局状态
├── Models/                    # 数据实体
│   ├── User.cs                # 用户
│   ├── ProductionRecord.cs    # 生产记录
│   ├── AlarmRecord.cs         # 报警记录 + 枚举
│   ├── SystemLog.cs           # 系统日志
│   ├── DeviceSetting.cs       # 设备配置
│   ├── DeviceState.cs         # 设备运行时状态
│   ├── LightState.cs          # 指示灯状态枚举
│   └── ModbusConfigHelper.cs  # Modbus 寄存器地址映射
├── ViewModels/                # 视图模型 (MVVM)
│   ├── DashBoardViewModels.cs # 监控看板逻辑
│   ├── AlarmViewModels.cs     # 报警页逻辑
│   ├── DataQueryViewModels.cs # 数据查询逻辑
│   ├── LogsViewModels.cs      # 日志页逻辑
│   └── SettingViewModels.cs   # 设置页逻辑
├── Views/                     # XAML 视图
│   ├── LoginWindow.xaml       # 登录窗口
│   ├── DashBoardView.xaml     # 监控看板
│   ├── AlarmView.xaml         # 报警管理
│   ├── DataQueryView.xaml     # 数据查询
│   ├── LogsView.xaml          # 运行日志
│   └── SettingView.xaml       # 系统设置
├── Service/                   # 业务服务层
│   ├── PlcService.cs          # Modbus RTU 串口通信
│   ├── AlarmService.cs        # 报警触发/恢复/确认
│   ├── DataService.cs         # 生产数据 CRUD + CSV 导出
│   ├── ConfigService.cs       # JSON 配置文件读写
│   ├── UserService.cs         # 用户认证与管理
│   ├── DbProvider.cs          # FreeSql + SQLite 入口
│   ├── MachineUiStateService.cs # 设备状态推断与指示灯
│   └── Logs/
│       ├── LogService.cs      # 日志封装
│       └── LogMaintenanceService.cs # 日志清理与维护
├── Converters/                # WPF 值转换器
│   ├── LightStateToBrushConverter.cs
│   └── ZeroToVisibilityConverter.cs
├── UserControls/              # 可复用控件
│   ├── NavigationBar.xaml     # 左侧导航栏
│   ├── StatusIndicator.xaml   # 在线状态指示
│   └── StatusLight.xaml       # 状态灯控件
├── Assests/                   # 样式与资源
└── docs/                      # 项目文档
```

## 核心设计

### PLC 通信

- 协议：Modbus RTU over SerialPort
- 工作模式：后台 Task 循环轮询（默认 500ms 间隔）
- 并发控制：`SemaphoreSlim` 异步锁，读写互斥
- 命令接口：`WriteCommandAsync(Start/Stop/Reset)` 写入线圈
- 自动重连：连接断开时 UI 状态灯同步变红

### 报警模型

```
  触发条件满足 ──→ TriggerAlarm ──→ 写入 DB + 触发事件 ──→ UI 弹窗 + 状态灯
       │
  条件恢复 ──→ RecoverAlarm ──→ 更新 DB (IsActive=false) ──→ 状态灯恢复
       │
  人工确认 ──→ AcknowledgeAlarm ──→ 记录操作人与时间 ──→ 报警归档
```

报警去重：同一报警码在未关闭前不会重复插入。

当前自动触发的报警条件：

- 液位低于 20%
- 加热温度高于设定温度 10℃
- 气压低于 0.5 bar

### 状态推断

当 PLC 未提供显式状态位时，`MachineUiStateService` 根据产量变化、故障标志等上下文推断设备状态（运行中/待机/复位中/故障），驱动指示灯颜色变化：

- 绿灯：正常运行
- 黄灯：复位中 / 待确认
- 红灯：故障 / 断连
- 灰灯：离线

## 项目亮点

- **工业级可靠性**：全局异常捕获 + 多通道日志 + 异步锁防竞态
- **解耦设计**：View ↔ ViewModel ↔ Service 三层分离，事件驱动跨层通信
- **可扩展**：DI 容器管理生命周期，新增页面只需注册 View + ViewModel
- **离线可用**：断开 PLC 仍可查询历史数据、导出报表
- **日志完善**：Serilog 四通道输出，SQLite 存储 Warning+ 级别便于事后分析

## License

MIT