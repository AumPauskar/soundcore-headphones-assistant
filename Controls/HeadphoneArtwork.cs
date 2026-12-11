using System.Windows;
using System.Windows.Media;
using SoundcoreControl.Models;

namespace SoundcoreControl.Controls;

/// <summary>
/// Renders stylized Soundcore over-ear headphones or true-wireless earbuds with
/// an ambient sound aura reflecting the active ANC / Transparency / Normal mode.
/// </summary>
public sealed class HeadphoneArtwork : FrameworkElement
{
    public static readonly DependencyProperty FormFactorProperty = DependencyProperty.Register(
        nameof(FormFactor),
        typeof(DeviceFormFactor),
        typeof(HeadphoneArtwork),
        new FrameworkPropertyMetadata(DeviceFormFactor.OverEarHeadphones, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AmbientModeProperty = DependencyProperty.Register(
        nameof(AmbientMode),
        typeof(AmbientSoundMode),
        typeof(HeadphoneArtwork),
        new FrameworkPropertyMetadata(AmbientSoundMode.NoiseCancellation, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsLightThemeProperty = DependencyProperty.Register(
        nameof(IsLightTheme),
        typeof(bool),
        typeof(HeadphoneArtwork),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public DeviceFormFactor FormFactor
    {
        get => (DeviceFormFactor)GetValue(FormFactorProperty);
        set => SetValue(FormFactorProperty, value);
    }

    public AmbientSoundMode AmbientMode
    {
        get => (AmbientSoundMode)GetValue(AmbientModeProperty);
        set => SetValue(AmbientModeProperty, value);
    }

    public bool IsLightTheme
    {
        get => (bool)GetValue(IsLightThemeProperty);
        set => SetValue(IsLightThemeProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (ActualWidth < 40 || ActualHeight < 40) return;

        double cx = ActualWidth / 2.0;
        double cy = ActualHeight / 2.0;
        double scale = Math.Min(ActualWidth, ActualHeight) / 140.0;

        // Ambient glow aura behind the device
        Color auraColor = AmbientMode switch
        {
            AmbientSoundMode.NoiseCancellation => Color.FromArgb(65, 0, 180, 255),
            AmbientSoundMode.Transparency => Color.FromArgb(60, 0, 224, 175),
            _ => Color.FromArgb(30, 140, 160, 190)
        };

        var auraBrush = new RadialGradientBrush(auraColor, Color.FromArgb(0, 0, 0, 0));
        dc.DrawEllipse(auraBrush, null, new Point(cx, cy), 64 * scale, 64 * scale);

        if (AmbientMode == AmbientSoundMode.NoiseCancellation)
        {
            var ringPen = new Pen(new SolidColorBrush(Color.FromArgb(55, 0, 210, 255)), 1.4);
            dc.DrawEllipse(null, ringPen, new Point(cx, cy), 52 * scale, 52 * scale);
            dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(28, 0, 210, 255)), 1.2), new Point(cx, cy), 60 * scale, 60 * scale);
        }
        else if (AmbientMode == AmbientSoundMode.Transparency)
        {
            var wavePen = new Pen(new SolidColorBrush(Color.FromArgb(65, 0, 230, 180)), 1.4) { DashStyle = DashStyles.Dot };
            dc.DrawEllipse(null, wavePen, new Point(cx, cy), 55 * scale, 55 * scale);
        }

        if (FormFactor == DeviceFormFactor.TrueWirelessEarbuds)
        {
            DrawEarbuds(dc, cx, cy, scale, IsLightTheme);
        }
        else
        {
            DrawOverEarHeadphones(dc, cx, cy, scale, IsLightTheme);
        }
    }

    private static void DrawOverEarHeadphones(DrawingContext dc, double cx, double cy, double s, bool light)
    {
        var metalBrush = new LinearGradientBrush(
            light ? Color.FromRgb(105, 118, 140) : Color.FromRgb(64, 74, 94),
            light ? Color.FromRgb(58, 68, 86) : Color.FromRgb(30, 36, 48),
            new Point(0, 0),
            new Point(1, 1));
        var cupBrush = new LinearGradientBrush(
            light ? Color.FromRgb(75, 86, 106) : Color.FromRgb(42, 48, 62),
            light ? Color.FromRgb(40, 48, 62) : Color.FromRgb(20, 24, 34),
            new Point(0, 0),
            new Point(1, 1));
        var accentBrush = new SolidColorBrush(Color.FromRgb(0, 190, 255));
        var rimPen = new Pen(new SolidColorBrush(light ? Color.FromArgb(95, 15, 23, 42) : Color.FromArgb(95, 255, 255, 255)), 1.2);

        // Headband arc
        var bandGeo = new PathGeometry();
        var bandFig = new PathFigure { StartPoint = new Point(cx - 34 * s, cy - 2 * s) };
        bandFig.Segments.Add(new ArcSegment(
            new Point(cx + 34 * s, cy - 2 * s),
            new Size(34 * s, 38 * s),
            0, false, SweepDirection.Clockwise, true));
        bandGeo.Figures.Add(bandFig);
        dc.DrawGeometry(null, new Pen(metalBrush, 8 * s) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, bandGeo);
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), 1.3), bandGeo);

        // Left & Right Ear Cups
        var leftCup = new Rect(cx - 43 * s, cy - 8 * s, 18 * s, 34 * s);
        var rightCup = new Rect(cx + 25 * s, cy - 8 * s, 18 * s, 34 * s);
        dc.DrawRoundedRectangle(cupBrush, rimPen, leftCup, 9 * s, 9 * s);
        dc.DrawRoundedRectangle(cupBrush, rimPen, rightCup, 9 * s, 9 * s);

        // Inner cushions
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(24, 28, 38)), null,
            new Rect(cx - 28 * s, cy - 4 * s, 6 * s, 26 * s), 3 * s, 3 * s);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(24, 28, 38)), null,
            new Rect(cx + 22 * s, cy - 4 * s, 6 * s, 26 * s), 3 * s, 3 * s);

        // Soundcore signature cyan accent rings on cups
        dc.DrawEllipse(null, new Pen(accentBrush, 1.8 * s), new Point(cx - 34 * s, cy + 9 * s), 4.5 * s, 7 * s);
        dc.DrawEllipse(null, new Pen(accentBrush, 1.8 * s), new Point(cx + 34 * s, cy + 9 * s), 4.5 * s, 7 * s);
    }

    private static void DrawEarbuds(DrawingContext dc, double cx, double cy, double s, bool light)
    {
        var bodyBrush = new LinearGradientBrush(
            light ? Color.FromRgb(82, 94, 114) : Color.FromRgb(56, 64, 82),
            light ? Color.FromRgb(40, 48, 64) : Color.FromRgb(22, 26, 36),
            new Point(0, 0),
            new Point(1, 1));
        var rimPen = new Pen(new SolidColorBrush(light ? Color.FromArgb(90, 15, 23, 42) : Color.FromArgb(90, 255, 255, 255)), 1.2);
        var cyanPen = new Pen(new SolidColorBrush(Color.FromRgb(0, 200, 255)), 1.6 * s);

        // Left bud + stem
        dc.DrawRoundedRectangle(bodyBrush, rimPen, new Rect(cx - 29 * s, cy - 4 * s, 7 * s, 26 * s), 3.5 * s, 3.5 * s);
        dc.DrawEllipse(bodyBrush, rimPen, new Point(cx - 23 * s, cy - 8 * s), 12 * s, 11 * s);
        dc.DrawLine(cyanPen, new Point(cx - 25.5 * s, cy + 2 * s), new Point(cx - 25.5 * s, cy + 15 * s));

        // Right bud + stem
        dc.DrawRoundedRectangle(bodyBrush, rimPen, new Rect(cx + 22 * s, cy - 4 * s, 7 * s, 26 * s), 3.5 * s, 3.5 * s);
        dc.DrawEllipse(bodyBrush, rimPen, new Point(cx + 23 * s, cy - 8 * s), 12 * s, 11 * s);
        dc.DrawLine(cyanPen, new Point(cx + 25.5 * s, cy + 2 * s), new Point(cx + 25.5 * s, cy + 15 * s));
    }
}
