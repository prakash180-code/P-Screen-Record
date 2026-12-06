namespace PScreenRecord.App.Views;

using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

public class BoolToRedBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool b && b)
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EF4444"));
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#9CA3AF"));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
