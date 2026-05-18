using Modbus.Device;
using SmartFillMonitor.Models;
using SmartFillMonitor.Service.Logs;
using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SmartFillMonitor.Service
{
    /// <summary>
    /// PLC通信，用于Modbus RTU串口通信获取数据
    /// 功能：
    /// 管理串口，连断开
    /// 周期性轮询PLC数据并且通过事件公布
    /// 提供命令接口给上层调用
    /// </summary>
    public static  class PlcService
    {
        //串口对象
        private static SerialPort? _SerialPort;
        //NModebus提供的ModbusMaster接口用于读取/写入寄存器
        private static IModbusSerialMaster _ModbusMaster;
        //取消令牌源，用于停止后台轮询任务
        private static CancellationTokenSource? _cts;
        //异步锁，确保同时只有一个读写操作，防止串口冲突
        private static readonly SemaphoreSlim _ioLock = new SemaphoreSlim(1, 1);
        //从站Id，默认1
        private const byte SlaveId = 1;


        /// <summary>
        /// 当读取到新的数据时触发该事件，用于UI显示
        /// </summary>
        public static event EventHandler<DeviceState>? DataReceived;



        /// <summary>
        /// 当连接状态发送变化时触发该事件（true连，false开
        /// </summary>
        public static event EventHandler<bool> ConnectionChanged;

        //只读属性，表示是否已经连上PLC
        public static bool IsConneccted=>_SerialPort!=null&&_SerialPort.IsOpen;


        /// <summary>
        /// 根据传入的系统设置，建立串口连接并且自动连接
        /// </summary>
        /// <param name="settings"></param>
        /// <returns></returns>
        public static async Task Initialize(DeviceSetting settings)
        {
            //先断开旧连接，防止资源泄露和串口重复打开
            await DisConnectAsync();
            if (settings is { AutoContent: true })
            {
                _SerialPort = new SerialPort()
                {
                    PortName = settings.PortName,
                    BaudRate = settings.BaudRate,
                    DataBits = settings.DataBits,
                    Parity = parseParity(settings.Parity),//字符串转枚举
                    StopBits = parseStops(settings.StopBits),
                };
                //尝试连接
                await ConnectAsync(); 
            }
        }
        //
        private static StopBits parseStops(string s) => Enum.TryParse<StopBits>(s, true, out var stops)? stops :StopBits.One;

        //字符串转枚举
        private static Parity parseParity(string s) => Enum.TryParse<Parity>(s, true, out var p) ? p : Parity.None;
        


        /// <summary>
        /// 打开串口并且创建Modbus master对象并且后台轮询数据
        /// </summary>
        /// <returns></returns>
        public static async  Task ConnectAsync()
        {
            if (IsConneccted) return;
            if (_SerialPort==null) return;
            try
            {
                _SerialPort.Open();
                _ModbusMaster = ModbusSerialMaster.CreateRtu(_SerialPort);
                //分别是读写的超时时间
                _ModbusMaster.Transport.ReadTimeout = 1000;
                _ModbusMaster.Transport.WriteTimeout = 1000;

                ConnectionChanged?.Invoke(null, true);
                LogService.Info($"PLC连接成功{_SerialPort.PortName}");
                _cts = new CancellationTokenSource();
                _=Task.Run(() =>PollDataLoop(_cts.Token));
            }
            catch (Exception ex)
            {

                ConnectionChanged?.Invoke(null, false);
                LogService.Error($"打开串口失败{_SerialPort.PortName}",ex);
            }
            await Task.CompletedTask;//保持签名一致
        }

        /// <summary>
        /// 安全断开串口连接 并且释放所有资源(取消后台轮询)
        /// </summary>
        /// <returns></returns>
        public static async Task DisConnectAsync()
        {
            // 取消后台实时查询任务
            _cts?.Cancel();

            // 等待异步锁，确保没有并发的读写操作后再释放/关闭资源
            await _ioLock.WaitAsync();
            try
            {
                if (_SerialPort != null)
                {
                    if (_SerialPort.IsOpen) { _SerialPort.Close(); }
                    _SerialPort.Dispose();
                    _SerialPort = null;
                }
                if (_ModbusMaster != null)
                {
                    _ModbusMaster.Dispose();
                    _ModbusMaster = null;
                }

                ConnectionChanged?.Invoke(null, false);
            }
            finally
            {
                // 始终释放信号量
                _ioLock.Release();
            }
        }

        /// <summary>
        /// 后台轮询循环，持续读取PLC状态并且DataReceived事件公布数据
        /// </summary>
        private static async Task PollDataLoop(CancellationToken token)
        {
            int errCount = 0;
            while (!token.IsCancellationRequested)//令牌没有被取消就一直轮询
            {
                try
                {
                    if (!IsConneccted)//如果没有连接就重连
                    {
                        await Task.Delay(1000, token);
                        continue;
                    }
                    var state = await ReadStateAsync();
                    errCount = 0;
                    DataReceived?.Invoke(null, state);
                    await Task.Delay(200, token);


                }
                catch (OperationCanceledException ex)
                {
                    break;//收到取消请求，跳出循环
                }
                catch (Exception ex)
                {

                    errCount++;
                    if (errCount >= 3)
                    {
                        LogService.Warn($"PLC通信异常:{ex.Message}");
                        ConnectionChanged?.Invoke(null, false);
                        errCount = 0;
                    }
                    await Task.Delay(1000, token);//等待一段时间重试
                }

            }
        }

        /// <summary>
        /// 从PLC读取当前设备状态并且封装为DeviceState对象返回
        /// </summary>
        /// <returns></returns>
        public static async Task<DeviceState> ReadStateAsync()
        {
            await _ioLock.WaitAsync();//等待异步锁
            try
            {
                if (_ModbusMaster==null) throw new InvalidOperationException("未连接");

                // 读取数值区。这里直接读取到 24 个寄存器，覆盖基础工艺数据和显式状态位。
                ushort[] registers = await _ModbusMaster.ReadHoldingRegistersAsync(SlaveId, 0, 24);
                // 读取条码区，单独放到 30~39，避免与状态位冲突。
                const ushort barcodeStart = 30;
                const ushort barcodeLength = 10;
                string barcode = string.Empty;
                try
                {
                    
                    ushort[] barcodeRes = await _ModbusMaster.ReadHoldingRegistersAsync(SlaveId, barcodeStart, barcodeLength);
                    //把ASCISS码转换
                    barcode = ConvertRegistersToString(barcodeRes);

                }
                catch (Exception ex)
                {

                    LogService.Warn($"读取条码失败{ex.Message}");
                }
                //封装DeviceState对象并返回
                return new DeviceState
                {
                    ActualCount = registers[ModbusConfigHelper.ActualCount],//根据ModbusConfigHelper中定义的地址索引读取对应寄存器的值
                    TargetCount = registers[ModbusConfigHelper.TargetCount],
                    //温度和时间类数据通常需要除以10或者100进行单位转换，具体取决于PLC的配置，这里假设需要除以100
                    CurrentTemp = registers[ModbusConfigHelper.CurrentTemp]/100.0,
                    SettingTemp = registers[ModbusConfigHelper.SettingTemp]/100.0,
                    RunningTime = registers[ModbusConfigHelper.RunningTime]/100.0,
                    CurrentCycleTime = registers[ModbusConfigHelper.CurrentCycleTime]/100.0,
                    StandardCycleTime = registers[ModbusConfigHelper.StandardCycleTime]/100.0,
                    LiquidLevel = registers[ModbusConfigHelper.LiquidLevel]/100.0,
                    ValueOpen = registers[ModbusConfigHelper.ValueOpen]==1,//1是true,2是false
                    AirPressure = registers[ModbusConfigHelper.AirPressure]/100.0,
                    BarCode = barcode,
                    // 这些显式状态位如果 PLC 已经提供，就直接映射为强语义状态。
                    // 如果现场还没有配置这些寄存器，当前值可能只是默认 0，后续联调时需要按真实协议修正。
                    IsRunning = ReadOptionalBool(registers, ModbusConfigHelper.IsRunning),
                    IsStopped = ReadOptionalBool(registers, ModbusConfigHelper.IsStopped),
                    IsResetting = ReadOptionalBool(registers, ModbusConfigHelper.IsResetting),
                    HasFault = ReadOptionalBool(registers, ModbusConfigHelper.HasFault),

                };
            }
            finally 
            {
                _ioLock.Release();
            }

        }

        /// <summary>
        /// 安全读取可选布尔状态位。
        /// 当寄存器越界时返回 null，让上层改用推断逻辑。
        /// </summary>
        private static bool? ReadOptionalBool(ushort[] registers, int index)
        {
            if (registers == null || index < 0 || index >= registers.Length)
            {
                return null;
            }

            return registers[index] == 1;
        }

        //ASCII码转换方法
        private static string ConvertRegistersToString(ushort[] Regs)
        {
            //空检查
            if (Regs == null || Regs.Length == 0) return string.Empty;
            {
                List<byte> bytes = new List<byte>();
                foreach (var reg in Regs)
                {
                    //如果寄存器为0 ，常用设备将0作为字符串结束 解析直接结束
                    if (reg == 0) break;
                    byte high = (byte)(reg>>8);//high为寄存器的高8位(高字节)
                    byte low = (byte)(reg& 0xff);//high为寄存器的低8位(低字节)
                    if (high != 0) bytes.Add(high);
                    if (low != 0) bytes.Add(low);
                }
                //ASCII序列化为字符串，并且去掉两端留白
                return Encoding.ASCII.GetString(bytes.ToArray()).Trim();

            }
        }

        /// <summary>
        /// 向PLC写入命令
        /// </summary>
        /// <param name="Command"></param>
        /// <param name="value"></param>
        /// <returns></returns>
        public static async Task WriteCommandAsync(string Command,bool value)
        {
            // 根据命令类型确定写入的线圈地址。
            ushort address = Command switch
            {
                "Start" => (ushort)1,
                "Stop" => (ushort)2,
                "Reset" => (ushort)3,
                _ => throw new ArgumentOutOfRangeException(nameof(Command), $"未知命令：{Command}")
            };
            await _ioLock.WaitAsync();
            try
            {
                
                // 没有建立 PLC 连接时直接抛出异常，让上层界面感知命令失败。
                if (_ModbusMaster == null) throw new InvalidOperationException("PLC未连接，无法写入命令");
             await _ModbusMaster.WriteSingleCoilAsync(SlaveId, address,value);//写入线圈命令，地址和布尔值
                LogService.Info($"写入指令：{Command}={value}");


            }
            catch (Exception ex)
            {

                LogService.Error($"写入指令失败：{Command}={value}", ex);
                throw;
            }
            finally 
            {
                _ioLock.Release();
            }
        }


            /// <summary>
            /// 获取计算机可用串口列表
            /// </summary>
            /// <returns></returns>
        public static string[] getAvailablePorts() =>SerialPort.GetPortNames();//直接调用SerialPort的静态方法获取当前计算机上所有可用的串口名称，并返回字符串数组



    }
}
