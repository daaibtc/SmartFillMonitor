# SmartFillMonitor — 智能灌装生产线监控系统

> 基于 WPF .NET 8 + Modbus RTU 的桌面端工业上位机 | 实时采集 · 报警管理 · 数据追溯 · 26 个单元测试全部通过

---

## 这是什么

给灌装机做了个上位机。PLC 走 Modbus 串口把温度、气压、液位、产量、节拍这些数据实时拉上来，画成曲线看板。温度和气压偏离设定值自动报警（分了四级），阀门异常、液位低、PLC 断连都有对应处理。每灌一瓶就记一条数据库，后面可以按时间段翻出来导出 CSV——生产报表直接就有了。

## 技术栈

| 层级 | 技术 |
|------|------|
| 框架 | .NET 8 WPF |
| 架构 | MVVM（CommunityToolkit.Mvvm）+ DI（Microsoft.Extensions.DI） |
| UI | HandyControl 3.5 + ScottPlot 5.1 实时图表 |
| 数据 | FreeSql ORM + SQLite |
| 通信 | Modbus RTU（NModbus4 + SerialPort） |
| 日志 | Serilog 四通道（文件滚动 / SQLite / 控制台 / WPF 控件） |
| 导出 | CsvHelper |
| 测试 | MSTest + 26 个自动化用例 |

## 系统架构

```mermaid
flowchart TD
    A["App 启动"] --> B["初始化核心服务"]
    B --> C["LoginWindow 登录"]
    C -->|"✔ 成功"| D["MainWindow 主窗口"]
    C -->|"✘ 取消"| X["Shutdown"]
    D --> P1["DashBoard 监控看板"]
    D --> P2["LogsView 运行日志"]
    D --> P3["DataQuery 数据查询"]
    D --> P4["AlarmView 报警管理"]
    D --> P5["SettingView 系统设置"]
```

## 功能一览

- **实时监控看板** — 产量进度条、温度曲线、气压/液位、节拍时间，一屏掌控
- **多级报警** — 信息 → 警告 → 错误 → 致命，自动触发 / 条件恢复 / 人工确认，报警去重
- **生产追溯** — 每件产品温控数据+灌装量+NG 判定+批次号全量入库，支持时间范围查询
- **CSV 导出** — 一键导出生产记录，对接 ERP/MES
- **用户管理** — 登录认证，管理员/操作员角色，密码修改
- **设备配置** — 串口参数、波特率、自动连接、报警音开关

## 快速开始

```bash
# 环境：Windows 10/11 + .NET 8 SDK
git clone https://github.com/daaibtc/SmartFillMonitor.git
cd SmartFillMonitor/SmartFillMonitor
dotnet restore
dotnet build
dotnet run

# 运行测试
dotnet test SmartFillMonitor.Tests/
```

首次启动默认账号：`admin` / `admin`

## PLC 通信方案

```
┌──────────┐   Modbus RTU    ┌──────────┐
│   PLC    │ ←──── 串口 ────→ │ WPF 上位机 │
│ (从站 1)  │   9600/8N1     │ 500ms 轮询  │
└──────────┘                 └──────────┘
```

- 后台 Task 循环轮询，异步锁保证读写互斥
- 自动解析 ASCII 条码、温度/气压单位换算
- 状态位缺失时根据产量变化和故障标志自动推断设备状态
- 三色指示灯：🟢 运行中 · 🟡 复位/待确认 · 🔴 故障/断连

## Modbus 寄存器映射

| 地址 | 字段 | 说明 |
|------|------|------|
| 0 | ActualCount | 当前产量 |
| 2 | CurrentTemp | 实时温度（÷100） |
| 7 | LiquidLevel | 液位（÷100） |
| 8 | ValueOpen | 阀门（1=开） |
| 9 | AirPressure | 气压（÷100） |
| 20-23 | 状态位 | IsRunning / IsStopped / IsResetting / HasFault |

## 项目结构

```
Models/         数据实体（User、AlarmRecord、ProductionRecord…）
ViewModels/     MVVM 视图模型（DashBoard、Alarm、DataQuery…）
Views/          XAML 页面（LoginWindow、DashBoardView…）
Service/        业务逻辑（PlcService、AlarmService、DataService…）
Converters/     WPF 值转换器
UserControls/   可复用 UI 控件
SmartFillMonitor.Tests/  26 个自动化测试
```

## License

MIT
