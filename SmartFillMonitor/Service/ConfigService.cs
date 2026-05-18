using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Documents.DocumentStructures;
using SmartFillMonitor.Models;
using SmartFillMonitor.Service.Logs;
//配置服务，负责读取和保存用户的设置
namespace SmartFillMonitor.Service
{
    //参数配置服务，负责读取和保存用户的设置
    public static class ConfigService
    {
        private const string SettingFileName = "device_settings.json";

        //防止多线程访问文件时发生冲突，使用信号量进行同步
        private static readonly SemaphoreSlim Iolock = new SemaphoreSlim(1, 1);

        //文件存放路径
        private static string Getsettingspath() => Path.Combine(AppContext.BaseDirectory, SettingFileName);

        //读取文件
        public static async Task<DeviceSetting> LoadSettingsAsync()
        {
            var path = Getsettingspath();
            DeviceSetting? setting = null;
            await Iolock.WaitAsync();//等待信号量，确保只有一个线程访问文件


            try
            {
                if (File.Exists(path))//如果文件不存在，返回默认设置
                {
                    try
                    {
                        var json = await File.ReadAllTextAsync(path);//异步打开文本文件，读取文件中的所有文本，然后关闭该文件
                        var opt = new JsonSerializerOptions
                        {
                            //获取或设置一个值，该值指示属性名称在反序列化期间是否使用不区分大小写的比较
                            PropertyNameCaseInsensitive = true
                        };
                        setting = JsonSerializer.Deserialize<DeviceSetting>(json, opt);//将json字符串反序列化为DeviceSetting对象
                        if (setting != null)
                        {
                            LogService.Info($"配置文件加载成功{path}");
                            return setting;
                        }
                    }
                    catch (JsonException jsonex)
                    {
                        LogService.Error($"配置文件格式错误，将其重置位默认值{jsonex.Message}");
                        BackupSettings(path);//备份文件，防止数据丢失

                    }
                    catch (Exception ex)
                    {
                        LogService.Error($"读取配置文件失败{ex.Message}");

                    }
                }
                else
                {
                    //文件不存在
                    LogService.Warn($"配置文件不存在{path},将创建默认配置");
                }
            }
            finally
            {
                //无论如何都要释放信号量，允许其他线程访问文件
                Iolock.Release();
            }

            if (setting == null)
            {
                setting = new DeviceSetting();
               await SaveSettingsAsync(setting);//保存方法

            }
            return setting;

        }

        //保存文件
        public static async Task<bool> SaveSettingsAsync(DeviceSetting setting)
        {
            if (setting==null)
                return false;
            
            var path = Getsettingspath();
            var tempPath = path + ".tmp";//临时文件路径，先将内容写入临时文件，然后再将临时文件重命名为正式文件，这样可以避免在写入过程中发生异常导致文件损坏
             
            await Iolock.WaitAsync();//等待信号量，确保只有一个线程访问文件
            try
            {
                var json = JsonSerializer.Serialize(setting, new JsonSerializerOptions { WriteIndented = true });//将DeviceSetting对象序列化为json字符串，并使用缩进格式化输出
                await File.WriteAllTextAsync(path, json);//异步将json字符串写入文件，如果文件不存在则创建该文件，如果文件已存在则覆盖该文件
                File.Move(tempPath,path,true);//覆盖写入
                LogService.Info("配置已保存");
                return true;//提示保存成功

            }
            catch (Exception ex)
            {
                LogService.Error($"保存配置文件失败", ex);
                return false;
            }
            finally
            {
                //无论如何都要释放信号量，允许其他线程访问文件
                Iolock.Release();
                if(File.Exists(tempPath))
                    {
                        try
                        {
                            File.Delete(tempPath);//删除临时文件
                        }
                        catch (Exception ex)
                        {
                        //日志记录删除临时文件失败的异常
                    }

                }
            }
        }

        //备份文件
           public static void BackupSettings(string originaPath)
        {
            if (File.Exists(originaPath))
            {

                try
                {
                    var backupPath = originaPath + ".bak" + DateTime.Now.ToString("yyyy-MM-dd-HH-mm-ss");//备份文件路径
                    File.Copy(originaPath, backupPath, true);//将原文件复制到备份文件，如果备份文件已存在则覆盖
                    LogService.Warn($"已备份损坏的备份文件{backupPath}");
                }
                catch (Exception ex)
                {
                    LogService.Error(" ");
                    //日志记录备份文件失败的异常 
                }
            }


        }
    }
}
