using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace SephiriaOptimizer.Converters;

/// <summary>
/// bool 값을 반전하는 컨버터
/// </summary>
public class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool b)
            return !b;
        return false;
    }
    
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool b)
            return !b;
        return false;
    }
}
