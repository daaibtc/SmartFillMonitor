# 报警板块说明

本文说明 SmartFillMonitor 的报警板块如何显示报警、如何触发报警、如何恢复/取消报警、如何人工确认，以及当前代码中需要注意的状态流转问题。

## 1. 报警板块在界面上的位置

用户从左侧导航栏进入“报警管理”页面后，会看到两个页签：

- **活动报警**：显示当前仍然存在的报警，也就是数据库中 `AlarmRecord.IsActive = true` 的记录。
- **历史报警**：按时间范围查询报警记录，默认查询最近一天到今天的记录。

```mermaid
flowchart LR
    A["主窗口 MainWindow"] --> B["左侧导航栏 NavigationBar"]
    B --> C["报警管理 AlarmView"]
    C --> D["活动报警<br/>ActiveAlarms"]
    C --> E["历史报警<br/>HistoryAlarms"]

    D --> D1["报警数量 ActiveAlarmCount"]
    D --> D2["报警卡片<br/>编码 / 级别 / 时间 / 说明"]
    D --> D3["刷新"]
    D --> D4["确认/复位"]

    E --> E1["开始时间"]
    E --> E2["结束时间"]
    E --> E3["查询"]
    E --> E4["历史报警表格"]
```

对应代码位置：

- 页面：`Views/AlarmView.xaml`
- 页面逻辑：`ViewModels/AlarmViewModels.cs`
- 报警服务：`Service/AlarmService.cs`
- 报警实体：`Models/AlarmRecord.cs`

## 2. 报警数据结构

每一条报警记录保存为 `AlarmRecord`，核心字段如下：

| 字段 | 含义 |
| --- | --- |
| `Id` | 报警记录主键，自增 |
| `alarmCode` | 报警类型，例如液位低、气压低、温度高 |
| `alarmLevel` | 报警级别：提示、警告、错误、致命 |
| `StartTime` | 报警触发时间 |
| `EndTime` | 报警恢复/结束时间 |
| `Duration` | 报警持续时间，单位秒 |
| `IsActive` | 是否为活动报警，`true` 表示还在报警中 |
| `IsAcknowledged` | 是否人工确认 |
| `AckTime` | 人工确认时间 |
| `AckUser` | 确认人 |
| `DynamicMessage` | 动态报警消息 |
| `Description` | 处理建议或说明 |

当前定义的报警编码：

| 编码 | 枚举 | 说明 |
| --- | --- | --- |
| `E1001` | `LowLiquidLevel` | 原料液位过低 |
| `E2001` | `LowAirPressure` | 压缩空气压力偏低 |
| `E3001` | `HighTemperature` | 加热温度过高 |
| `E4001` | `PLCFault` | PLC 通信故障 |
| `E5001` | `SystemError` | 系统内部故障 |

## 3. 报警是怎么触发的

报警触发入口是：

```csharp
AlarmService.TriggerAlarmAsync(AlarmRecord alarmRecord)
```

触发步骤如下：

```mermaid
flowchart TD
    A["外部检测到异常<br/>例如液位低、气压低、温度高、PLC故障"] --> B["创建 AlarmRecord"]
    B --> C["调用 AlarmService.TriggerAlarmAsync"]
    C --> D{"数据库中是否已有<br/>相同 alarmCode 的活动报警？"}
    D -->|有| E["直接返回<br/>避免重复插入同类活动报警"]
    D -->|没有| F["插入 AlarmRecord 到数据库"]
    F --> G["重新读取数据库记录<br/>拿到 Id 等字段"]
    G --> H["写入报警日志"]
    H --> I["触发 AlarmTriggered 事件"]
    I --> J["AlarmViewModels 收到事件"]
    I --> K["MachineUiStateService 收到事件"]
    J --> L["活动报警列表顶部新增一条报警"]
    J --> M["ActiveAlarmCount +1"]
    K --> N["设备状态显示报警中<br/>状态灯变红"]
```

重点逻辑：

1. 系统会先查数据库，判断是否已经存在同一 `alarmCode` 且 `IsActive = true` 的记录。
2. 如果已经存在，说明这个报警还没恢复，系统不会重复插入。
3. 如果不存在，才会插入新报警记录。
4. 插入成功后，`AlarmTriggered` 事件会通知界面刷新。

因此，同一种报警在未恢复前，只会保留一条活动记录，不会每次轮询都刷出一堆重复报警。

## 4. 活动报警是怎么显示出来的

`AlarmViewModels` 在构造时订阅报警事件：

```csharp
AlarmService.AlarmTriggered += OnAlarmTriggered;
```

收到 `AlarmTriggered` 后，会把数据库记录转换成界面模型 `AlarmUiModel`：

```mermaid
flowchart LR
    A["AlarmRecord 数据库实体"] --> B["AlarmUiModel.FromAlarmRecord"]
    B --> C["Code<br/>例如 E1001"]
    B --> D["Title<br/>报警级别描述"]
    B --> E["TimeStr<br/>MM-dd HH:mm:ss"]
    B --> F["Description<br/>处理说明"]
    C --> G["活动报警卡片"]
    D --> G
    E --> G
    F --> G
```

界面卡片展示的信息包括：

- 报警编码：例如 `E1001`
- 报警标题：当前代码取的是报警级别描述，例如“警告”“错误”
- 报警说明：`Description`
- 触发时间：`StartTime`
- 操作按钮：`确认/复位`

## 5. 报警怎么恢复/取消

“取消报警”在当前服务层更准确地叫 **报警恢复**，入口是：

```csharp
AlarmService.RecoverAlarmAsync(AlarmCode alarmCode)
```

它适合在异常信号恢复正常时调用。例如液位恢复、压力恢复、温度恢复、PLC 通信恢复。

```mermaid
flowchart TD
    A["外部检测到异常条件消失<br/>例如液位恢复正常"] --> B["调用 RecoverAlarmAsync(alarmCode)"]
    B --> C{"数据库中是否存在<br/>该 alarmCode 的活动报警？"}
    C -->|没有| D["直接返回"]
    C -->|有| E["读取活动报警 activeAlarm"]
    E --> F["IsActive = false"]
    F --> G["EndTime = 当前时间"]
    G --> H["Duration = EndTime - StartTime"]
    H --> I["更新数据库"]
    I --> J["写入恢复日志"]
    J --> K["触发 AlarmRecovered 事件"]
    K --> L["MachineUiStateService 重新计算状态灯"]
```

恢复后的结果：

- 这条报警不再属于“活动报警”。
- 记录仍然保留在数据库中。
- 后续可以在“历史报警”里查询到。
- 状态灯会重新根据设备连接、运行、复位等状态计算。

需要注意：当前 `AlarmViewModels` 只订阅了 `AlarmTriggered`，没有订阅 `AlarmRecovered`。所以报警恢复后，活动报警列表不会自动移除，通常需要点击“刷新”重新加载活动报警列表，或者后续补充 `AlarmRecovered` 订阅来自动移除。

## 6. 人工确认/复位是怎么设计的

界面上的“确认/复位”按钮绑定到：

```csharp
AcknowledegAlarmCommand
```

执行流程如下：

```mermaid
flowchart TD
    A["用户点击活动报警卡片上的<br/>确认/复位"] --> B["AlarmViewModels.AcknowledegAlarm"]
    B --> C["调用 AlarmService.AcknowledgeAlarmAsync(alarm.Id, operatorName)"]
    C --> D{"数据库更新成功？"}
    D -->|成功| E["从 ActiveAlarms 移除该卡片"]
    E --> F["ActiveAlarmCount -1"]
    D -->|失败| G["界面保持不变"]
```

从业务语义上，人工确认一般表示：

- 操作员已经看到这条报警。
- 系统记录确认时间和确认人。
- 是否能真正消除报警，应取决于设备异常是否已经恢复。

也就是说，比较清晰的状态应该是：

```mermaid
stateDiagram-v2
    [*] --> ActiveUnack: 触发报警
    ActiveUnack --> ActiveAck: 人工确认
    ActiveUnack --> RecoveredUnack: 异常恢复
    ActiveAck --> RecoveredAck: 异常恢复
    RecoveredUnack --> RecoveredAck: 人工确认
    RecoveredAck --> [*]
```

推荐理解：

- `IsActive = true`：设备异常仍然存在。
- `IsActive = false`：设备异常已经恢复。
- `IsAcknowledged = true`：人已经确认看过。
- `IsAcknowledged = false`：还没有人工确认。

## 7. 当前代码里的一个状态问题

当前 `AcknowledgeAlarmAsync` 的实现如下：

```csharp
var result = await DbProvider.Fsql.Update<AlarmRecord>()
    .Set(a => a.IsActive, true)
    .Set(a => a.AckTime, DateTime.Now)
    .Set(a => a.AckUser, operatorName)
    .Where(a => a.Id == alarmId && !a.IsActive)
    .ExecuteAffrowsAsync();
```

这里有两个问题需要留意：

1. 它只允许确认 `!IsActive` 的报警，也就是已经恢复的报警。
2. 但确认时又把 `IsActive` 设置为 `true`，这会把已经恢复的报警重新改成活动报警。

而界面“活动报警”列表传入的报警通常是 `IsActive = true` 的记录，所以点击“确认/复位”时，数据库条件 `!a.IsActive` 不满足，实际大概率不会确认成功。

更符合字段含义的写法通常应该是：

```csharp
.Set(a => a.IsAcknowledged, true)
.Set(a => a.AckTime, DateTime.Now)
.Set(a => a.AckUser, operatorName)
.Where(a => a.Id == alarmId && !a.IsAcknowledged)
```

如果希望“确认/复位”按钮同时能让活动报警从页面消失，还需要明确业务规则：

- 方案 A：只确认，不消除。报警仍在活动列表，直到设备信号恢复。
- 方案 B：确认后从当前页面隐藏，但数据库仍保留 `IsActive = true`。
- 方案 C：按钮改为“确认”，报警恢复由 `RecoverAlarmAsync` 根据设备信号自动完成。
- 方案 D：按钮改为“强制复位”，人工操作同时把 `IsActive` 置为 `false`，但这要谨慎，因为可能掩盖真实设备故障。

从设备监控系统角度，推荐 **方案 C**：人工确认只记录人已知晓，报警是否消除必须由设备状态恢复决定。

## 8. 历史报警怎么查询

历史报警页点击“查询”后，执行：

```csharp
AlarmService.GetAlarmHistoryAsync(
    1,
    20,
    HistoryStartDate,
    HistoryEndDate.AddDays(1),
    AlarmLevel.All)
```

查询逻辑：

```mermaid
flowchart TD
    A["用户选择开始时间和结束时间"] --> B["点击查询"]
    B --> C["LoadHistoryAlarmCommand"]
    C --> D["GetAlarmHistoryAsync"]
    D --> E["按 StartTime >= 开始时间过滤"]
    D --> F["按 EndTime <= 结束时间+1天过滤"]
    D --> G["按报警级别过滤<br/>当前传 AlarmLevel.All"]
    E --> H["按 StartTime 倒序"]
    F --> H
    G --> H
    H --> I["取第 1 页，每页 20 条"]
    I --> J["绑定到 HistoryAlarms"]
    J --> K["DataGrid 显示历史报警"]
```

当前历史查询展示字段：

- `Code`
- `Title`
- `Description`
- `TriggerTime`

## 9. 总结流程图

```mermaid
flowchart TD
    A["设备/系统检测"] --> B{"是否异常？"}
    B -->|异常| C["TriggerAlarmAsync"]
    C --> D["写入活动报警<br/>IsActive = true"]
    D --> E["通知 UI"]
    E --> F["活动报警列表显示"]
    E --> G["主界面状态灯变红"]

    B -->|恢复正常| H["RecoverAlarmAsync"]
    H --> I["结束报警<br/>IsActive = false<br/>写入 EndTime / Duration"]
    I --> J["进入历史记录"]
    I --> K["通知状态灯重新计算"]

    F --> L["人工确认"]
    L --> M["记录 AckTime / AckUser / IsAcknowledged"]
    M --> N["保留审计痕迹"]
```

一句话概括：**报警由设备或系统异常触发，恢复由异常条件消失触发，人工确认只应该表示操作员已知晓；历史报警负责保存完整追溯记录。**
