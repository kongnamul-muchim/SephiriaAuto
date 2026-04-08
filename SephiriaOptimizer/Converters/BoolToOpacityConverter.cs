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

/// <summary>
/// 우선 강화 별표시 컨버터
/// 선택됨: ★ (Gold, Bold)
/// 선택안됨: ☆ (Gray)
/// </summary>
public class PriorityStarConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool isPriority)
        {
            return isPriority ? "★" : "☆";
        }
        return "";
    }
    
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// 우선 강화 색상 컨버터
/// 선택됨: Gold
/// 선택안됨: Gray
/// </summary>
public class PriorityForegroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool isPriority)
        {
            return isPriority ? "Gold" : "Gray";
        }
        return "Gray";
    }
    
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}