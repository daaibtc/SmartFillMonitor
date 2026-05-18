# 主页监控按钮时序图

本文描述 `主页监控` 页面中三个核心按钮的调用过程：

- 开始生产
- 停止生产
- 复位

重点说明它们如何影响其他 UI，尤其是三色灯、设备状态、顶部批次号和主页卡片数据。

## 一、当前代码里的关键说明

当前项目中和三色灯有关的状态有两份：

1. `DashBoardViewModels.IndicatorState`  
   由“开始生产 / 停止生产 / 复位”按钮直接修改。

2. `MainWindowViewModels.IndicatorState`  
   顶部三色灯 `StatusLight` 实际绑定的是这一份状态。

也就是说，**从当前代码实现来看，按钮会修改主页 ViewModel 里的灯状态，但主窗口顶部三色灯并没有真正接收到这次变化**。  
所以严格来说：

- **设备状态文字会变化**
- **主页实时数据会继续被 PLC 轮询刷新**
- **顶部批次号会继续随 PLC 数据更新**
- **但顶部三色灯目前不会因为这三个按钮而自动变化**

下面时序图分成两层表达：

- “当前代码实际发生了什么”
- “理论上你希望它影响到的 UI”

---

## 二、开始生产时序图

```mermaid
sequenceDiagram
    actor U as 用户
    participant DV as DashBoardView
    participant DVM as DashBoardViewModels
    participant PLC as PlcService
    participant P as PLC设备
    participant MWVM as MainWindowViewModels
    participant TOP as 顶部三色灯 StatusLight
    participant UI as 主页其他UI

    U->>DV: 点击“启动生产”
    DV->>DVM: StartProductionCommand
    DVM->>DVM: DeviceStatus = 启动中...
    DVM->>DVM: IndicatorState = Green
    Note over DVM: 当前只更新了 DashBoardViewModels 内部灯状态

    DVM->>PLC: WriteCommandAsync("Start", true)
    PLC->>P: 写入启动线圈
    P-->>PLC: 命令接收
    PLC-->>DVM: 写入完成

    DVM->>DVM: 延时 200ms
    DVM->>DVM: DeviceStatus = 运行中...

    loop PLC后台每200ms轮询
        PLC->>P: ReadStateAsync()
        P-->>PLC: 返回 DeviceState
        PLC-->>DVM: DataReceived(state)
        PLC-->>MWVM: DataReceived(state)
        DVM->>UI: 刷新产量/温度/液位/节拍/阀门状态
        MWVM->>UI: 刷新顶部当前批次号
    end

    Note over MWVM,TOP: 当前代码中没有把 DVM.IndicatorState 同步到 MWVM.IndicatorState
    Note over TOP: 所以顶部三色灯当前不会可靠变绿
```

### 开始生产对 UI 的影响

- `主页监控` 中 `设备状态` 文本：`启动中...` -> `运行中...`
- `主页监控` 中实时卡片：继续通过 PLC 轮询刷新
- `阀门状态 / 液位 / 产量 / 温度 / 节拍`：由 `DataReceived` 更新
- `顶部当前生产批次号`：由 `MainWindowViewModels` 订阅 `PlcService.DataReceived` 后更新
- `顶部三色灯`：**按当前代码，理论想变绿，但实际绑定链路没接通**

---

## 三、停止生产时序图

```mermaid
sequenceDiagram
    actor U as 用户
    participant DV as DashBoardView
    participant DVM as DashBoardViewModels
    participant PLC as PlcService
    participant P as PLC设备
    participant MWVM as MainWindowViewModels
    participant TOP as 顶部三色灯 StatusLight
    participant UI as 主页其他UI

    U->>DV: 点击“停止生产”
    DV->>DVM: StopProductionCommand
    DVM->>DVM: DeviceStatus = 停止中...
    DVM->>DVM: IndicatorState = Red

    DVM->>PLC: WriteCommandAsync("Stop", true)
    PLC->>P: 写入停止线圈
    P-->>PLC: 命令接收
    PLC-->>DVM: 写入完成

    DVM->>DVM: 延时 2000ms
    DVM->>DVM: DeviceStatus = 已停止...

    loop PLC后台继续轮询
        PLC->>P: ReadStateAsync()
        P-->>PLC: 返回 DeviceState
        PLC-->>DVM: DataReceived(state)
        PLC-->>MWVM: DataReceived(state)
        DVM->>UI: 刷新产量/温度/液位/节拍/阀门状态
        MWVM->>UI: 刷新顶部批次号
    end

    Note over TOP: 当前代码里顶部三色灯不会自动收到 Red 状态
```

### 停止生产对 UI 的影响

- `设备状态` 文本：`停止中...` -> `已停止...`
- PLC 若停止输出动作，后续轮询数据可能表现为：
  - 阀门关闭
  - 产量不再增长
  - 运行相关参数趋于稳定
- 顶部批次号仍然可能保留最近一次 PLC 读到的批次
- 顶部三色灯：**当前代码下不会稳定切换为红灯**

---

## 四、复位时序图

```mermaid
sequenceDiagram
    actor U as 用户
    participant DV as DashBoardView
    participant DVM as DashBoardViewModels
    participant PLC as PlcService
    participant P as PLC设备
    participant MWVM as MainWindowViewModels
    participant TOP as 顶部三色灯 StatusLight
    participant UI as 主页其他UI

    U->>DV: 点击“复位”
    DV->>DVM: ResetProductionCommand
    DVM->>DVM: DeviceStatus = 复位中...
    DVM->>DVM: IndicatorState = Yellow

    DVM->>PLC: WriteCommandAsync("Stop", false)
    PLC->>P: 写入停止线圈=false
    P-->>PLC: 命令接收
    PLC-->>DVM: 写入完成

    DVM->>DVM: 延时 200ms
    DVM->>PLC: WriteCommandAsync("Reset", true)
    PLC->>P: 写入复位线圈=true
    P-->>PLC: 命令接收
    PLC-->>DVM: 写入完成

    DVM->>DVM: 延时 200ms
    DVM->>PLC: WriteCommandAsync("Reset", false)
    PLC->>P: 释放复位线圈
    P-->>PLC: 命令接收
    PLC-->>DVM: 写入完成

    DVM->>DVM: DeviceStatus = 已就绪
    DVM->>DVM: IndicatorState = Off

    loop PLC后台继续轮询
        PLC->>P: ReadStateAsync()
        P-->>PLC: 返回 DeviceState
        PLC-->>DVM: DataReceived(state)
        PLC-->>MWVM: DataReceived(state)
        DVM->>UI: 刷新页面实时数据
        MWVM->>UI: 刷新顶部批次号
    end

    Note over PLC: 当前 PlcService.WriteCommandAsync 中<br/>非 Start 命令都会写到地址2
    Note over PLC: 所以 Reset 现在实际上没有独立地址
    Note over TOP: 顶部三色灯当前也不会自动同步为黄灯/灭灯
```

### 复位对 UI 的影响

- `设备状态` 文本：`复位中...` -> `已就绪`
- 主页实时数据继续由 PLC 轮询刷新
- 如果 PLC 复位后把状态寄存器清零，页面数据会逐步显示为复位后的状态
- 顶部三色灯：**当前代码下不会自动同步到黄灯再灭灯**

---

## 五、三色灯联动现状说明

### 1. 当前已存在的三色灯绑定

主窗口顶部三色灯绑定的是：

- `MainWindowViewModels.IndicatorState`

而按钮修改的是：

- `DashBoardViewModels.IndicatorState`

因此当前链路是断开的。

### 2. 当前真正会被刷新到“其他 UI”的内容

当前三个按钮能可靠影响到的其他 UI 主要是两类：

1. **主页自身状态文字**
   - `DeviceStatus`

2. **PLC 轮询驱动的全局/局部 UI**
   - 主页卡片数据
   - 阀门开启/关闭状态
   - 液位显示
   - 顶部当前批次号

### 3. 当前代码里的另外一个关键问题

`PlcService.WriteCommandAsync` 里命令地址是这样分配的：

- `Start` -> 地址 `1`
- 其他所有命令 -> 地址 `2`

这意味着：

- `Stop` 写地址 `2`
- `Reset` 写地址 `3`

所以 **Reset 现在已经是独立 PLC 地址**，时序图里应按 `Reset` coil 正常触发来理解。

---

## 六、如果你要在报告里怎么表述

你可以直接这样写：

> 在主页监控页面中，开始生产、停止生产和复位按钮均通过 `DashBoardViewModels` 调用 `PlcService.WriteCommandAsync()` 向 PLC 发送控制命令。  
> PLC 在接收到命令后，后台轮询线程继续周期性读取设备状态，并通过 `DataReceived` 事件更新主页的产量、温度、液位、节拍、阀门状态以及主窗口顶部的批次号等信息。  
> 当前版本中，三色灯状态在页面 ViewModel 中已定义，但由于主窗口三色灯绑定的是另一份状态数据，因此按钮对顶部三色灯的联动尚未完全打通。
