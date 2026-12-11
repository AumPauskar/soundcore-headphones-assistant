using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using SoundcoreControl.Models;

namespace SoundcoreControl.Converters;

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool flag = value is bool b && b;
        if (Invert) flag = !flag;
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class StringNotEmptyToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string s && !string.IsNullOrWhiteSpace(s) ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class PresetActiveConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values.Length == 2 && ReferenceEquals(values[0], values[1]);

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class EqualsToBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is null || parameter is null) return false;
        if (value.Equals(parameter)) return true;
        return string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true && parameter is not null ? parameter : Binding.DoNothing;
}

public sealed class EqualsToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is null || parameter is null) return Visibility.Collapsed;
        bool eq = value.Equals(parameter) || string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase);
        return eq ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class BatteryColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        int pct = value is int i ? i : 100;
        if (pct <= 20) return new SolidColorBrush(Color.FromRgb(255, 86, 86));
        if (pct <= 45) return new SolidColorBrush(Color.FromRgb(255, 184, 64));
        return new SolidColorBrush(Color.FromRgb(0, 214, 155));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class AutoPowerOffLabelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is int mins ? (mins == 0 ? "Never" : $"{mins} min") : "30 min";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class GestureActionLabelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not ButtonGestureAction action) return "";
        return action switch
        {
            ButtonGestureAction.PlayPause => "Play / Pause",
            ButtonGestureAction.NextTrack => "Next Track",
            ButtonGestureAction.PreviousTrack => "Previous Track",
            ButtonGestureAction.VolumeUp => "Volume Up",
            ButtonGestureAction.VolumeDown => "Volume Down",
            ButtonGestureAction.AmbientSoundCycle => "Ambient Sound (ANC)",
            ButtonGestureAction.VoiceAssistant => "Voice Assistant",
            ButtonGestureAction.BassUpToggle => "BassUp Toggle",
            ButtonGestureAction.None => "Disabled",
            _ => action.ToString()
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class WindowWidthToColumnsConverter : IValueConverter
{
    public double Breakpoint { get; set; } = 1040;
    public int WideColumns { get; set; } = 4;
    public int NarrowColumns { get; set; } = 2;

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double width && width > 0)
            return width < Breakpoint ? NarrowColumns : WideColumns;
        return WideColumns;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
