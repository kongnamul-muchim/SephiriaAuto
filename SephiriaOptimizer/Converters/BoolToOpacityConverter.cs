using System.Globalization;
using System.Windows.Data;

namespace SephiriaOptimizer.Converters;

/// <summary>
/// bool 값을 Opacity로 변환하는 컨버터 (true=1.0, false=0.3)
/// </summary>
public class BoolToOpacityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool b)
            return b ? 1.0 : 0.3;
        return 1.0;
    }
    
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double d)
            return d > 0.5;
        return true;
    }
}
