using SmartFillMonitor.Models;
using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace SmartFillMonitor.Converters
{
    /// <summary>
    /// 将灯状态转换成对应颜色。
    /// 这里返回 WPF 自己的 Color 类型，避免和 System.Drawing.Color 混用导致界面不更新。
    /// </summary>
    public class LightStateToBrushConverter : IValueConverter
    {
        private static readonly Color OffColor = Colors.DimGray;
        private static readonly Color GreenColor = Colors.LimeGreen;
        private static readonly Color YellowColor = Colors.Gold;
        private static readonly Color RedColor = Colors.Red;

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var state = value is LightState lightState ? lightState : LightState.Off;
            var role = ((parameter as string) ?? string.Empty).Trim().ToLowerInvariant();

            if (state == LightState.Off)
            {
                return OffColor;
            }

            return role switch
            {
                "green" => state == LightState.Green ? GreenColor : OffColor,
                "yellow" => state == LightState.Yellow ? YellowColor : OffColor,
                "red" => state == LightState.Red ? RedColor : OffColor,
                _ => OffColor
            };
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
