# SmartFillMonitor 项目结构图

## 1. 项目目录结构图

```mermaid
flowchart TD
    A["SmartFillMonitor/"] --> A1["App.xaml / App.xaml.cs<br/>应用程序启动与初始化"]
    A --> A2["MainWindow.xaml / MainWindow.xaml.cs<br/>主窗口外壳"]
    A --> A3["MainWindowViewModels.cs<br/>主界面导航与全局状态管理"]
    A --> B["Views/<br/>页面与窗口"]
    A --> C["ViewModels/<br/>页面视图模型逻辑"]
    A --> D["Models/<br/>数据实体与运行时模型"]
    A --> E["Service/<br/>业务服务层"]
    A --> F["UserControls/<br/>可复用界面组件"]
    A --> G["Converters/<br/>WPF 数据绑定转换器"]
    A --> H["Assests/Styles/<br/>主题与样式资源"]
    A --> I["docs/<br/>项目文档"]
    A --> J["bin/<br/>编译输出目录"]
    A --> K["obj/<br/>编译中间文件"]
    A --> L[".vs/<br/>Visual Studio 本地缓存"]

    B --> B1["LoginWindow.xaml<br/>登录窗口"]
    B --> B2["DashBoardView.xaml<br/>主页监控页面"]
    B --> B3["LogsView.xaml<br/>运行日志页面"]
    B --> B4["DataQueryView.xaml<br/>数据查询页面"]
    B --> B5["AlarmView.xaml<br/>报警管理页面"]
    B --> B6["SettingView.xaml<br/>系统设置页面"]

    C --> C1["DashBoardViewModels.cs<br/>主页监控逻辑"]
    C --> C2["LogsViewModels.cs<br/>日志页面逻辑"]
    C --> C3["DataQueryViewModels.cs<br/>数据查询逻辑"]
    C --> C4["AlarmViewModels.cs<br/>报警页面逻辑"]
    C --> C5["SettingViewModels.cs<br/>系统设置逻辑"]

    D --> D1["User.cs<br/>用户实体"]
    D --> D2["ProductionRecord.cs<br/>生产记录实体"]
    D --> D3["AlarmRecord.cs<br/>报警记录实体"]
    D --> D4["SystemLog.cs<br/>系统日志实体"]
    D --> D5["DeviceSetting.cs<br/>设备配置模型"]
    D --> D6["DeviceState.cs / LightState.cs<br/>运行时状态模型"]
    D --> D7["ModbusConfigHelper.cs<br/>PLC/Modbus 辅助类"]

    E --> E1["DbProvider.cs<br/>FreeSql 与 SQLite 入口"]
    E --> E2["UserService.cs<br/>用户认证与用户管理"]
    E --> E3["DataService.cs<br/>生产数据查询与导出"]
    E --> E4["AlarmService.cs<br/>报警触发、恢复、确认"]
    E --> E5["ConfigService.cs<br/>JSON 配置读写"]
    E --> E6["PlcService.cs<br/>PLC 通信服务"]
    E --> E7["Logs/LogService.cs<br/>日志封装服务"]

    F --> F1["NavigationBar.xaml<br/>左侧导航栏"]
    F --> F2["StatusIndicator.xaml<br/>在线状态指示组件"]
    F --> F3["StatusLight.xaml<br/>指示灯组件"]

    G --> G1["LightStateToBrushConverter.cs<br/>状态转颜色"]
    G --> G2["ZeroToVisibilityConverter.cs<br/>数值转可见性"]

    I --> I1["architecture-diagrams.md<br/>架构与流程图"]
    I --> I2["project-structure-diagram.md<br/>项目结构图"]
```

## 2. 项目分层关系图

```mermaid
flowchart LR
    U["用户操作"] --> V["Views 视图层"]
    V --> VM["ViewModels 视图模型层"]
    VM --> S["Service 业务服务层"]
    S --> M["Models 数据模型层"]
    S --> DB["SQLite / JSON / PLC"]
    M --> DB
```

## 3. 推荐阅读顺序

1. `App.xaml.cs`：先看程序如何启动、初始化数据库和打开登录窗口
2. `MainWindow.xaml` 与 `MainWindowViewModels.cs`：看主界面框架和页面导航逻辑
3. `Views/` 与对应的 `ViewModels/`：看每个页面负责什么功能
4. `Service/`：看登录、报警、数据、配置、PLC 通信这些核心业务
5. `Models/`：最后回头看各类数据实体和状态模型
