using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace SoundcoreControl.Controls;

/// <summary>
/// Interactive Soundcore-style 8-band parametric spline EQ curve with direct node dragging
/// and optional BassUp curve overlay. Also supports read-only mini preview mode.
/// </summary>
public sealed class EqCurveCanvas : FrameworkElement
{
    public static readonly DependencyProperty BandValuesProperty = DependencyProperty.Register(
        nameof(BandValues),
        typeof(double[]),
        typeof(EqCurveCanvas),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BassUpProperty = DependencyProperty.Register(
        nameof(BassUp),
        typeof(bool),
        typeof(EqCurveCanvas),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsReadOnlyPreviewProperty = DependencyProperty.Register(
        nameof(IsReadOnlyPreview),
        typeof(bool),
        typeof(EqCurveCanvas),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsLightThemeProperty = DependencyProperty.Register(
        nameof(IsLightTheme),
        typeof(bool),
        typeof(EqCurveCanvas),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public event Action<int, double>? BandDragged;

    private static readonly string[] Labels = ["100", "200", "400", "800", "1.6k", "3.2k", "6.4k", "12.8k"];
    private int _draggingBand = -1;
    private int _hoveredBand = -1;

    public EqCurveCanvas()
    {
        ClipToBounds = true;
    }

    public double[]? BandValues
    {
        get => (double[]?)GetValue(BandValuesProperty);
        set => SetValue(BandValuesProperty, value);
    }

    public bool BassUp
    {
        get => (bool)GetValue(BassUpProperty);
        set => SetValue(BassUpProperty, value);
    }

    public bool IsReadOnlyPreview
    {
        get => (bool)GetValue(IsReadOnlyPreviewProperty);
        set => SetValue(IsReadOnlyPreviewProperty, value);
    }

    public bool IsLightTheme
    {
        get => (bool)GetValue(IsLightThemeProperty);
        set => SetValue(IsLightThemeProperty, value);
    }

    public void RefreshVisual() => InvalidateVisual();

    private (double left, double right, double top, double bottom) GetPlotBounds()
    {
        if (IsReadOnlyPreview)
        {
            return (8, Math.Max(16, ActualWidth - 8), 8, Math.Max(16, ActualHeight - 8));
        }
        return (40, Math.Max(60, ActualWidth - 20), 18, Math.Max(40, ActualHeight - 26));
    }

    private Point[] ComputePoints(double[] values)
    {
        var (left, right, top, bottom) = GetPlotBounds();
        double w = right - left;
        double h = bottom - top;
        var pts = new Point[8];

        for (int i = 0; i < 8; i++)
        {
            double db = i < values.Length ? values[i] : 0.0;
            if (BassUp && i <= 1)
            {
                db = Math.Clamp(db + (i == 0 ? 3.0 : 1.5), -6.0, 6.0);
            }
            double x = left + (i / 7.0) * w;
            double norm = (6.0 - Math.Clamp(db, -6.0, 6.0)) / 12.0;
            double y = top + norm * h;
            pts[i] = new Point(x, y);
        }
        return pts;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (ActualWidth < 20 || ActualHeight < 20) return;

        var values = BandValues ?? new double[8];
        var (left, right, top, bottom) = GetPlotBounds();
        double w = right - left;
        double h = bottom - top;

        bool light = IsLightTheme;

        if (!IsReadOnlyPreview)
        {
            // Background subtle rounded panel
            dc.DrawRoundedRectangle(
                new SolidColorBrush(light ? Color.FromRgb(245, 248, 253) : Color.FromRgb(18, 22, 31)),
                new Pen(new SolidColorBrush(light ? Color.FromArgb(45, 15, 23, 42) : Color.FromArgb(40, 255, 255, 255)), 1),
                new Rect(0, 0, ActualWidth, ActualHeight),
                14, 14);

            // Horizontal dB lines
            var gridPen = new Pen(new SolidColorBrush(light ? Color.FromArgb(26, 15, 23, 42) : Color.FromArgb(26, 255, 255, 255)), 1);
            var zeroPen = new Pen(new SolidColorBrush(light ? Color.FromArgb(95, 0, 149, 232) : Color.FromArgb(65, 0, 180, 255)), 1) { DashStyle = DashStyles.Dash };
            var labelBrush = new SolidColorBrush(light ? Color.FromRgb(91, 103, 125) : Color.FromRgb(126, 138, 160));
            var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            int[] dbTicks = [6, 3, 0, -3, -6];
            foreach (int tick in dbTicks)
            {
                double y = top + ((6.0 - tick) / 12.0) * h;
                dc.DrawLine(tick == 0 ? zeroPen : gridPen, new Point(left, y), new Point(right, y));

                string txt = tick > 0 ? $"+{tick}" : $"{tick}";
                var ft = new FormattedText(txt, CultureInfo.InvariantCulture, System.Windows.FlowDirection.LeftToRight, typeface, 10.5, labelBrush, dpi);
                dc.DrawText(ft, new Point(10, y - ft.Height / 2));
            }

            // Vertical frequency guide lines + labels
            for (int i = 0; i < 8; i++)
            {
                double x = left + (i / 7.0) * w;
                dc.DrawLine(gridPen, new Point(x, top), new Point(x, bottom));
                var ft = new FormattedText(Labels[i], CultureInfo.InvariantCulture, System.Windows.FlowDirection.LeftToRight, typeface, 10, labelBrush, dpi);
                dc.DrawText(ft, new Point(x - ft.Width / 2, bottom + 5));
            }
        }
        else
        {
            double zeroY = top + 0.5 * h;
            dc.DrawLine(new Pen(new SolidColorBrush(light ? Color.FromArgb(40, 15, 23, 42) : Color.FromArgb(40, 255, 255, 255)), 1), new Point(left, zeroY), new Point(right, zeroY));
        }

        var pts = ComputePoints(values);
        var curveGeometry = BuildCatmullRomGeometry(pts, closedToBottom: false, bottom);
        var fillGeometry = BuildCatmullRomGeometry(pts, closedToBottom: true, bottom);

        var fillBrush = new LinearGradientBrush(
            Color.FromArgb(IsReadOnlyPreview ? (byte)75 : (byte)95, 0, 195, 255),
            Color.FromArgb(4, 0, 180, 255),
            new Point(0.5, 0),
            new Point(0.5, 1));
        dc.DrawGeometry(fillBrush, null, fillGeometry);

        // Soft outer glow stroke
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(60, 0, 210, 255)), IsReadOnlyPreview ? 4 : 6), curveGeometry);

        // Main crisp Soundcore cyan stroke
        var strokeBrush = new LinearGradientBrush(
            Color.FromRgb(0, 174, 255),
            Color.FromRgb(0, 238, 255),
            new Point(0, 0.5),
            new Point(1, 0.5));
        dc.DrawGeometry(null, new Pen(strokeBrush, IsReadOnlyPreview ? 2.2 : 2.8) { LineJoin = PenLineJoin.Round }, curveGeometry);

        if (!IsReadOnlyPreview)
        {
            for (int i = 0; i < pts.Length; i++)
            {
                bool active = i == _draggingBand || i == _hoveredBand;
                double radius = active ? 7.5 : 5.5;

                if (active)
                {
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(70, 0, 229, 255)), null, pts[i], 13, 13);
                }

                dc.DrawEllipse(
                    new SolidColorBrush(light ? Color.FromRgb(255, 255, 255) : Color.FromRgb(14, 18, 28)),
                    new Pen(new SolidColorBrush(active
                        ? (light ? Color.FromRgb(0, 138, 216) : Color.FromRgb(0, 238, 255))
                        : (light ? Color.FromRgb(0, 149, 232) : Color.FromRgb(0, 184, 255))), 2.5),
                    pts[i],
                    radius,
                    radius);
            }

            // Floating dB readout pill when dragging
            if (_draggingBand >= 0 && _draggingBand < pts.Length)
            {
                double val = _draggingBand < values.Length ? values[_draggingBand] : 0;
                string badge = val > 0 ? $"+{val:0.0} dB" : $"{val:0.0} dB";
                var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
                var ft = new FormattedText(
                    badge,
                    CultureInfo.InvariantCulture,
                    System.Windows.FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                    11,
                    Brushes.White,
                    dpi);

                double bx = Math.Clamp(pts[_draggingBand].X - (ft.Width + 14) / 2, left, right - ft.Width - 14);
                double by = Math.Max(4, pts[_draggingBand].Y - 30);
                var rect = new Rect(bx, by, ft.Width + 14, 20);
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0, 148, 230)), null, rect, 6, 6);
                dc.DrawText(ft, new Point(bx + 7, by + 2.5));
            }
        }
    }

    private static PathGeometry BuildCatmullRomGeometry(Point[] pts, bool closedToBottom, double bottomY)
    {
        var fig = new PathFigure { StartPoint = pts[0], IsClosed = closedToBottom };
        for (int i = 0; i < pts.Length - 1; i++)
        {
            Point p0 = i == 0 ? pts[0] : pts[i - 1];
            Point p1 = pts[i];
            Point p2 = pts[i + 1];
            Point p3 = i + 2 < pts.Length ? pts[i + 2] : pts[^1];

            Point c1 = new(p1.X + (p2.X - p0.X) / 6.0, p1.Y + (p2.Y - p0.Y) / 6.0);
            Point c2 = new(p2.X - (p3.X - p1.X) / 6.0, p2.Y - (p3.Y - p1.Y) / 6.0);

            fig.Segments.Add(new BezierSegment(c1, c2, p2, true));
        }

        if (closedToBottom)
        {
            fig.Segments.Add(new LineSegment(new Point(pts[^1].X, bottomY), false));
            fig.Segments.Add(new LineSegment(new Point(pts[0].X, bottomY), false));
        }

        var geo = new PathGeometry();
        geo.Figures.Add(fig);
        geo.Freeze();
        return geo;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (IsReadOnlyPreview) return;

        var pos = e.GetPosition(this);
        var values = BandValues ?? new double[8];
        var pts = ComputePoints(values);

        int nearest = -1;
        double minDist = double.MaxValue;
        for (int i = 0; i < pts.Length; i++)
        {
            double dist = Math.Abs(pos.X - pts[i].X);
            if (dist < minDist)
            {
                minDist = dist;
                nearest = i;
            }
        }

        if (nearest >= 0 && minDist <= 34)
        {
            _draggingBand = nearest;
            CaptureMouse();
            UpdateDraggedBand(pos);
            InvalidateVisual();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsReadOnlyPreview) return;

        var pos = e.GetPosition(this);
        if (_draggingBand >= 0 && e.LeftButton == MouseButtonState.Pressed)
        {
            UpdateDraggedBand(pos);
            InvalidateVisual();
            return;
        }

        var pts = ComputePoints(BandValues ?? new double[8]);
        int hover = -1;
        for (int i = 0; i < pts.Length; i++)
        {
            double dx = pos.X - pts[i].X;
            double dy = pos.Y - pts[i].Y;
            if (dx * dx + dy * dy <= 16 * 16)
            {
                hover = i;
                break;
            }
        }

        if (hover != _hoveredBand)
        {
            _hoveredBand = hover;
            Cursor = hover >= 0 ? Cursors.SizeNS : Cursors.Arrow;
            InvalidateVisual();
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_draggingBand >= 0)
        {
            _draggingBand = -1;
            ReleaseMouseCapture();
            InvalidateVisual();
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoveredBand != -1)
        {
            _hoveredBand = -1;
            Cursor = Cursors.Arrow;
            InvalidateVisual();
        }
    }

    private void UpdateDraggedBand(Point pos)
    {
        var (_, _, top, bottom) = GetPlotBounds();
        double norm = Math.Clamp((pos.Y - top) / (bottom - top), 0.0, 1.0);
        double db = Math.Round(6.0 - norm * 12.0, 1);
        BandDragged?.Invoke(_draggingBand, db);
    }
}
