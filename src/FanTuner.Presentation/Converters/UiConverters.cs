using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using FanTuner.Domain.Enums;
using MediaColor = System.Windows.Media.Color;

namespace FanTuner.Presentation.Converters;

public sealed class TemperatureToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var temp = value is float f ? f : 0f;
        return temp switch
        {
            < 50 => new SolidColorBrush(MediaColor.FromRgb(0xA6, 0xE3, 0xA1)),
            < 70 => new SolidColorBrush(MediaColor.FromRgb(0xF9, 0xE2, 0xAF)),
            < 85 => new SolidColorBrush(MediaColor.FromRgb(0xFA, 0xBD, 0x8F)),
            _ => new SolidColorBrush(MediaColor.FromRgb(0xF3, 0x8B, 0xA8))
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class DutyToPercentWidthConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2 || values[0] is not double maxWidth || values[1] is not byte duty)
            return 0d;

        return maxWidth * duty / 100d;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class ControlModeToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not ControlMode mode || parameter is not string target)
            return Visibility.Collapsed;

        return mode.ToString().Equals(target, StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class FanSpeedFormatConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not float rpm || rpm <= 0)
            return "—";

        return $"{rpm:F0} RPM";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true ? false : true;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
