using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using SoundcoreControl.Models;
using SoundcoreControl.Services;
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
        ThemeService.ThemeApplied += OnThemeApplied;
        StudioEqCanvas.BandDragged += OnCanvasBandDragged;
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        UpdateTitleBarTheme(ThemeService.IsCurrentlyLight);
        InitializeTrayIcon();
        SyncEqCanvases();
    }

    private void OnThemeApplied(bool isLight)
    {
        UpdateTitleBarTheme(isLight);
        StudioEqCanvas.RefreshVisual();
        HomeEqPreviewCanvas.RefreshVisual();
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

        ThemeService.ThemeApplied -= OnThemeApplied;
        _trayIcon?.Dispose();
        _trayIcon = null;
        _viewModel.PersistSettings();
        _viewModel.Dispose();
    }

    private static Icon CreateSoundcoreTrayIcon()
    {
        try
        {
            var streamInfo = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"));
            if (streamInfo is not null)
            {
                using var stream = streamInfo.Stream;
                return new Icon(stream);
            }
        }
        catch
        {
            // Fallback below.
        }
        return SystemIcons.Application;
    }

    private void UpdateTitleBarTheme(bool isLight)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        int dark = isLight ? 0 : 1;
        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
    }

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
}
