# 数据查询板块说明

本文说明 SmartFillMonitor 的数据查询板块如何展示生产记录、如何查询数据、如何导出 CSV，以及底层数据流和需要注意的细节。

## 1. 数据查询板块在界面上的位置

用户从左侧导航栏进入"数据查询"页面后，会看到一个包含时间筛选区 + 数据表格的页面。

```mermaid
flowchart LR
    A["主窗口 MainWindow"] --> B["左侧导航栏 NavigationBar"]
    B --> C["数据查询 DataQueryView"]
    C --> D["时间筛选区"]
    C --> E["生产记录表格"]

    D --> D1["开始时间 DateTimePicker"]
    D --> D2["结束时间 DateTimePicker"]
    D --> D3["查询按钮"]
    D --> D4["导出CSV按钮"]

    E --> E1["时间列"]
    E --> E2["批次号列"]
    E --> E3["实产列"]
    E --> E4["目标列"]
    E --> E5["设定温度列"]
    E --> E6["是否Ng列"]
```

对应代码位置：
- 页面：`Views/DataQueryView.xaml`
- 页面逻辑：`ViewModels/DataQueryViewModels.cs`
- 数据服务：`Service/DataService.cs`
- 生产记录实体：`Models/ProductionRecord.cs`
- 数据库访问：`Service/DbProvider.cs`

## 2. 生产记录数据结构

每一条生产记录保存为 `ProductionRecord`，存储在 SQLite 数据库的 `ProductionRecords` 表中。

| 字段 | 类型 | 含义 |
| --- | --- | --- |
| `Id` | `long` | 主键，自增 |
| `Time` | `DateTime` | 生产记录时间戳，默认当前时间 |
| `BatchNo` | `string?` | 批次号，最长50字符 |
| `SettingTemp` | `double` | 设定温度 |
| `ActualTemp` | `double` | 实际温度 |
| `FillWeight` | `double` | 灌装容量 |
| `ActualCount` | `int` | 当前累计产量（实产） |
| `TargeCount` | `int` | 目标产量 |
| `IsNg` | `bool` | 是否NG（不合格） |
| `NgReason` | `string?` | NG原因，最长50字符 |
| `CycleTime` | `double` | 单产品花费时间（节拍） |
| `Operator` | `string?` | 操作员，最长100字符 |

> **注意**：表格中只展示了 6 个字段（时间、批次号、实产、目标、设定温度、是否Ng），但 `ProductionRecord` 实体包含 12 个字段。其余字段（实际温度、灌装容量、NG原因、节拍、操作员）在数据库中完整保存，导出 CSV 时也会一并输出。

## 3. 查询流程

### 3.1 默认时间范围

页面加载时，ViewModel 的默认值：
- `StartDate` = 7 天前（`DateTime.Today.AddDays(-7)`）
- `EndDate` = 今天（`DateTime.Today`）

### 3.2 查询按钮流程

```mermaid
flowchart TD
    A["用户选择开始/结束时间"] --> B["点击查询按钮"]
    B --> C["QueryCommand → QueryAsync()"]
    C --> D["构造查询区间：start ~ end+1天-1微秒"]
    D --> E["DataService.QueryProductionRecordAsync(start, endInclusive)"]
    E --> F["FreeSql: SELECT * FROM ProductionRecords<br/>WHERE Time >= start AND Time <= endInclusive"]
    F --> G["按 Time 降序排列"]
    G --> H["清空现有 Records 集合"]
    H --> I["逐条添加到 ObservableCollection"]
    I --> J["DataGrid 自动刷新显示"]
```

关键代码逻辑（`DataQueryViewModels.QueryAsync`）：

```csharp
var start = StartDate ?? DateTime.Today.AddDays(-7);
var end = EndDate ?? DateTime.Today;
var endInclusive = end.AddDays(1).AddMicroseconds(-1);
var list = await DataService.QueryProductionRecordAsync(start, endInclusive);
Records.Clear();
foreach (var r in list.OrderByDescending(r => r.Time))
    Records.Add(r);
```

**区间处理说明**：
- 用户选择的 `EndDate` 只精确到"天"（如 2026-05-11），但数据库记录精确到微秒
- 代码将结束时间扩展为 `end.AddDays(1).AddMicroseconds(-1)`，即当天最后一微秒
- 这样用户选择 5月11日作为结束日期时，实际上能查到 5月11日全天的数据

### 3.3 数据服务查询方法

`DataService.QueryProductionRecordAsync`：

```csharp
public static async Task<List<ProductionRecord>> QueryProductionRecordAsync(DateTime start, DateTime end)
{
    return await DbProvider.Fsql.Select<ProductionRecord>()
        .Where(r => r.Time >= start && r.Time <= end)
        .ToListAsync();
}
```

- 直接使用 FreeSql 的 `Select` + `Where` 构造 SQL 查询
- 不带分页，一次性返回时间范围内的所有记录
- 当前没有限制最大查询条数，如果时间跨度很大，需要注意数据量

## 4. CSV 导出流程

```mermaid
flowchart TD
    A["用户点击导出CSV"] --> B["ExportCommand → ExportAsync()"]
    B --> C{"Records 是否为空？"}
    C -->|是| D["直接返回，不弹出对话框"]
    C -->|否| E["弹出 SaveFileDialog"]
    E --> F{"用户选择了保存路径？"}
    F -->|取消| G["返回"]
    F -->|确认| H["DataService.ExportToCsvAsync(records, filePath)"]
    H --> I["CsvHelper 写入 CSV 文件"]
    I --> J["写入成功"]
    H -->|异常| K["LogService.Error 记录错误日志"]
```

导出细节：
- 使用 CsvHelper 库进行 CSV 序列化
- 默认文件名格式：`ProductionRecord_2026-05-11_143000.csv`（含时间戳）
- 文件过滤器限定为 `.csv` 格式
- 导出的是 `Records.ToList()`，即当前 DataGrid 中显示的记录
- **导出的 CSV 包含 `ProductionRecord` 的全部 12 个字段**，不限于表格展示的 6 列

## 5. DataGrid 展示列说明

表格使用 WPF `DataGrid`，只读模式，自动生成列关闭（`AutoGenerateColumns="False"`），手动定义了 6 列：

| 列标题 | 绑定字段 | 宽度 | 备注 |
| --- | --- | --- | --- |
| 时间 | `Time`，格式化 `G` | 200px | 通用日期时间格式（如 2026/5/11 14:30:00）|
| 批次号 | `BatchNo` | 默认 | 字符串，可为空 |
| 实产 | `ActualCount` | 默认 | 当前累计产量 |
| 目标 | `TargeCount` | 默认 | 目标产量 |
| 设定温度 | `SettingTemp` | 默认 | `double` 类型 |
| 是否Ng | `IsNg` | 默认 | `true`/`false` |

## 6. 数据写入路径（配套理解）

虽然数据查询板块只负责"读"，但理解数据是如何写入的有助于理解数据来源：

```mermaid
flowchart LR
    A["PLC 实时采集生产数据"] --> B["PlcService 轮询"]
    B --> C["构造 ProductionRecord 对象"]
    C --> D["DataService.SaveProductionRecordAsync"]
    D --> E["FreeSql INSERT 到 SQLite"]
    E --> F["ProductionRecords 表"]
    F --> G["DataQueryView 查询展示"]
```

写入方法：

```csharp
public static async Task SaveProductionRecordAsync(ProductionRecord record)
{
    await DbProvider.Fsql.Insert(record).ExecuteAffrowsAsync();
}
```

## 7. 数据库架构

系统使用 **SQLite** 数据库，通过 **FreeSql** ORM 框架访问。

`DbProvider` 是一个静态单例类，采用双重检查锁定（double-check locking）确保线程安全：

```csharp
public static void Initialize(string connectionString, FreeSql.DataType data = FreeSql.DataType.Sqlite)
{
    if (Fsql != null) return;
    lock (_lock)
    {
        if (Fsql != null) return;
        Fsql = new FreeSql.FreeSqlBuilder()
            .UseConnectionString(data, connectionString)
            .UseAdoConnectionPool(true)  // 开启连接池
            .UseAutoSyncStructure(true)  // 自动同步表结构
            .UseLazyLoading(false)       // 关闭懒加载
            .Build();
    }
}
```

关键特性：
- `UseAutoSyncStructure(true)`：启动时自动根据实体类同步/创建数据库表结构
- `UseAdoConnectionPool(true)`：启用 ADO.NET 连接池，提高并发查询性能
- `UseMonitorCommand`：控制台输出每条 SQL 和执行耗时，方便调试
- `UseLazyLoading(false)`：关闭懒加载，避免 N+1 查询问题

## 8. 使用的 NuGet 包

数据查询板块依赖以下核心 NuGet 包：

| 包名 | 用途 |
| --- | --- |
| `CommunityToolkit.Mvvm` | MVVM 工具包，提供 `ObservableObject`、`[ObservableProperty]`、`[RelayCommand]` |
| `FreeSql` | ORM 框架，数据库 CRUD 操作 |
| `FreeSql.Provider.Sqlite` | FreeSql 的 SQLite 数据库提供程序 |
| `CsvHelper` | CSV 文件读写库 |
| `HandyControl` | WPF UI 控件库，提供 `DateTimePicker` 等控件 |

## 9. MVVM 架构说明

数据查询板块遵循 MVVM 模式：

```mermaid
flowchart TD
    subgraph View
        A["DataQueryView.xaml<br/>XAML 界面定义"]
    end
    subgraph ViewModel
        B["DataQueryViewModels.cs<br/>数据和命令"]
    end
    subgraph Model
        C["ProductionRecord.cs<br/>数据实体"]
    end
    subgraph Service
        D["DataService.cs<br/>数据服务层"]
        E["DbProvider.cs<br/>数据库访问"]
    end

    A -->|"DataContext 绑定"| B
    B -->|"操作数据"| D
    D -->|"SQL 查询"| E
    E -->|"返回实体"| C
    C -->|"ObservableCollection"| B
    B -->|"ItemsSource 绑定"| A
```

- `[ObservableProperty]` 自动生成 `INotifyPropertyChanged` 属性，UI 自动响应数据变更
- `[RelayCommand]` 自动生成 `ICommand` 实现，处理按钮点击
- View 通过 `DataContext` 绑定 ViewModel，不直接操作数据

## 10. 当前代码中值得注意的细节

### 10.1 无分页限制

`QueryProductionRecordAsync` 一次性返回所有符合条件的记录，不做分页。如果时间范围很大（如几个月），可能返回大量数据，造成：
- 内存占用较高
- UI 渲染卡顿

**建议**：如果后续有大量数据查询需求，可以考虑增加分页参数，或限制单次查询最大行数。

### 10.2 导出仅导出当前表格显示的数据

`ExportAsync` 导出的是 `Records.ToList()`，即当前查询结果。如果用户查询了 7 天数据（假设有 10 万条），导出会一次性序列化全部记录。

### 10.3 CSV 序列化使用 InvariantCulture

```csharp
await using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);
```

使用 `InvariantCulture` 确保不同系统区域设置下数值格式一致（如小数点统一使用 `.`）。

### 10.4 实际温度 vs 设定温度

- `SettingTemp`（设定温度）在表格中展示
- `ActualTemp`（实际温度）在实体中存在，但表格中不展示
- 如需对比设定温度和实际温度的偏差，可通过 CSV 导出后查看

### 10.5 时间排序

查询结果按 `Time` 降序排列（`OrderByDescending`），即最新的记录显示在最前面。

## 11. 总结流程图

```mermaid
flowchart TD
    A["用户进入数据查询页面"] --> B["默认显示最近7天日期范围"]
    B --> C["用户可修改开始/结束时间"]
    C --> D["点击查询"]
    D --> E["FreeSql 查询 SQLite"]
    E --> F["返回 ProductionRecord 列表"]
    F --> G["按时间降序填充 DataGrid"]
    G --> H{"用户操作？"}
    H -->|"修改时间再次查询"| C
    H -->|"点击导出CSV"| I["弹出保存对话框"]
    I --> J["CsvHelper 写入文件"]
    J --> K["完成"]
```

一句话概括：**数据查询板块从 SQLite 数据库中按时间范围检索生产记录，以降序展示在 DataGrid 中，并支持将当前查询结果导出为 CSV 文件。**
