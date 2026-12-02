using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using SoundcoreControl.Models;
using SoundcoreControl.ViewModels;

namespace SoundcoreControl;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private bool _isExplicitExit;

    public MainWindow()
    {
        InitializeComponent();

        _viewModel = new MainViewModel();
        DataContext = _viewModel;

        Loaded += OnWindowLoaded;
        Closing += OnWindowClosing;

        _viewModel.EqCurveVisualChanged += SyncEqCanvases;
        StudioEqCanvas.BandDragged += OnCanvasBandDragged;
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        EnableDarkTitleBar();
        InitializeTrayIcon();
        SyncEqCanvases();
    }

    private void SyncEqCanvases()
    {
        double[] values = _viewModel.CurrentBandValues;
        StudioEqCanvas.BandValues = values;
        HomeEqPreviewCanvas.BandValues = values;
        StudioEqCanvas.RefreshVisual();
        HomeEqPreviewCanvas.RefreshVisual();
    }

    private void OnCanvasBandDragged(int bandIndex, double dbValue)
    {
        _viewModel.UpdateEqBandFromCurve(bandIndex, dbValue);
        SyncEqCanvases();
    }

    private void InitializeTrayIcon()
    {
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Open Soundcore Control", null, (_, _) => RestoreWindow());
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Noise Cancellation", null, (_, _) => _viewModel.AmbientMode = AmbientSoundMode.NoiseCancellation);
        menu.Items.Add("Normal Mode", null, (_, _) => _viewModel.AmbientMode = AmbientSoundMode.Normal);
        menu.Items.Add("Transparency Mode", null, (_, _) => _viewModel.AmbientMode = AmbientSoundMode.Transparency);
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ForceClose());

        _trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Text = "Soundcore Control",
            Icon = CreateSoundcoreTrayIcon(),
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => RestoreWindow();
    }

    private void RestoreWindow()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    public void ForceClose()
    {
        _isExplicitExit = true;
        Close();
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_isExplicitExit && _viewModel.MinimizeToTray)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        _trayIcon?.Dispose();
        _trayIcon = null;
        _viewModel.PersistSettings();
        _viewModel.Dispose();
    }

    private static Icon CreateSoundcoreTrayIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using var bgBrush = new LinearGradientBrush(
            new System.Drawing.Point(0, 0),
            new System.Drawing.Point(32, 32),
            Color.FromArgb(0, 149, 255),
            Color.FromArgb(0, 229, 255));
        g.FillEllipse(bgBrush, 1, 1, 30, 30);

        using var font = new Font("Segoe UI", 16, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel);
        using var textBrush = new SolidBrush(Color.FromArgb(6, 18, 30));
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("S", font, textBrush, new RectangleF(0, 0, 32, 32), sf);

        IntPtr hIcon = bmp.GetHicon();
        return System.Drawing.Icon.FromHandle(hIcon);
    }

    private void EnableDarkTitleBar()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        int dark = 1;
        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
    }

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
}
