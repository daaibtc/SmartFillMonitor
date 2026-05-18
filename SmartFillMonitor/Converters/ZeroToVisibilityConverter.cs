using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;

//值转换器：当输入值为0时返回Visible，否则返回Collapsed
namespace SmartFillMonitor.Converters
{
    class ZeroToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int Count)//判断输入值是否为整数类型
            {
                return Count == 0 ? Visibility.Visible : Visibility.Collapsed;//如果输入值为0返回Visible，否则返回Collapsed
            }
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
