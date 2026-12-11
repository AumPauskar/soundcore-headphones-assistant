using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using SoundcoreControl.Models;

namespace SoundcoreControl.Services;

/// <summary>
/// Resolves System/Dark/Light theme modes and updates dynamic application brush resources at runtime.
/// </summary>
public static class ThemeService
{
    public static AppThemeMode CurrentMode { get; private set; } = AppThemeMode.System;
    public static bool IsCurrentlyLight { get; private set; }

    public static event Action<bool>? ThemeApplied;

    private static bool _listeningToSystem;

    public static void Initialize(AppThemeMode mode)
    {
        if (!_listeningToSystem)
        {
            SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
            _listeningToSystem = true;
        }
        ApplyTheme(mode);
    }

    public static void Shutdown()
    {
        if (_listeningToSystem)
        {
            SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
            _listeningToSystem = false;
        }
    }

    public static void ApplyTheme(AppThemeMode mode)
    {
        CurrentMode = mode;
        bool useLight = mode switch
        {
            AppThemeMode.Light => true,
            AppThemeMode.Dark => false,
            _ => IsSystemLightThemeEnabled()
        };

        IsCurrentlyLight = useLight;
        var resources = System.Windows.Application.Current?.Resources;
        if (resources is not null)
        {
            if (useLight)
            {
                ApplyLightBrushes(resources);
            }
            else
            {
                ApplyDarkBrushes(resources);
            }
        }

        ThemeApplied?.Invoke(useLight);
    }

    public static bool IsSystemLightThemeEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int value)
            {
                return value != 0;
            }
        }
        catch
        {
            // Fallback to dark theme if registry lookup fails.
        }
        return false;
    }

    private static void OnSystemPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (CurrentMode != AppThemeMode.System) return;
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => ApplyTheme(AppThemeMode.System));
        }
    }

    private static void ApplyDarkBrushes(ResourceDictionary r)
    {
        SetSolid(r, "BgDeepBrush", 11, 13, 18);
        SetSolid(r, "BgSidebarBrush", 15, 19, 27);
        SetSolid(r, "BgTopBarBrush", 13, 16, 23);
        SetSolid(r, "BgCardBrush", 20, 24, 34);
        SetGradient(r, "BgHeroCardBrush", Color.FromRgb(22, 28, 41), Color.FromRgb(17, 21, 32));
        SetSolid(r, "BgSubPanelBrush", 17, 21, 31);
        SetSolid(r, "BgWellBrush", 14, 18, 26);
        SetSolid(r, "BgSurfaceBrush", 28, 34, 48);
        SetSolid(r, "BgHoverBrush", 36, 44, 61);
        SetSolid(r, "BgChipSelectedBrush", 18, 43, 63);
        SetSolid(r, "BgNavHoverBrush", 25, 32, 46);
        SetSolid(r, "BgNavSelectedBrush", 20, 41, 60);
        SetSolid(r, "BgBannerBrush", 17, 25, 39);
        SetSolid(r, "BorderBannerBrush", 31, 52, 77);
        SetSolid(r, "BgPopupBrush", 24, 30, 43);
        SetSolid(r, "BgComboSelectedBrush", 20, 50, 72);
        SetSolid(r, "BgBadgeBrush", 22, 40, 59);
        SetSolid(r, "BorderBadgeBrush", 31, 74, 110);
        SetSolid(r, "BgBatteryPillBrush", 27, 34, 49);
        SetSolid(r, "BgInspectorBrush", 13, 17, 25);
        SetSolid(r, "BgInspectorItemBrush", 19, 25, 36);
        SetSolid(r, "BgInputBrush", 24, 31, 45);
        SetSolid(r, "BgSliderTrackBrush", 34, 41, 58);
        SetSolid(r, "BgSliderThumbBrush", 11, 15, 23);
        SetSolid(r, "BgToggleTrackOffBrush", 40, 49, 68);
        SetSolid(r, "BgToggleThumbOffBrush", 200, 210, 227);
        SetSolid(r, "BgCheckBoxOffBrush", 14, 18, 26);
        SetSolid(r, "BorderCheckBoxOffBrush", 57, 68, 92);

        SetSolid(r, "CyanBrush", 0, 180, 255);
        SetSolid(r, "CyanBrightBrush", 0, 229, 255);
        SetSolid(r, "MintBrush", 0, 214, 155);
        SetSolid(r, "WarningBrush", 255, 184, 64);
        SetSolid(r, "HexTextBrush", 158, 214, 255);
        SetSolid(r, "TextPrimaryBrush", 244, 247, 252);
        SetSolid(r, "TextSecondaryBrush", 149, 161, 184);
        SetSolid(r, "BorderBrushSubtle", 35, 43, 59);
    }

    private static void ApplyLightBrushes(ResourceDictionary r)
    {
        SetSolid(r, "BgDeepBrush", 242, 245, 250);
        SetSolid(r, "BgSidebarBrush", 255, 255, 255);
        SetSolid(r, "BgTopBarBrush", 247, 249, 252);
        SetSolid(r, "BgCardBrush", 255, 255, 255);
        SetGradient(r, "BgHeroCardBrush", Color.FromRgb(255, 255, 255), Color.FromRgb(239, 245, 252));
        SetSolid(r, "BgSubPanelBrush", 243, 246, 251);
        SetSolid(r, "BgWellBrush", 234, 238, 245);
        SetSolid(r, "BgSurfaceBrush", 232, 237, 245);
        SetSolid(r, "BgHoverBrush", 220, 228, 240);
        SetSolid(r, "BgChipSelectedBrush", 223, 243, 255);
        SetSolid(r, "BgNavHoverBrush", 238, 242, 248);
        SetSolid(r, "BgNavSelectedBrush", 225, 242, 254);
        SetSolid(r, "BgBannerBrush", 237, 246, 253);
        SetSolid(r, "BorderBannerBrush", 187, 221, 245);
        SetSolid(r, "BgPopupBrush", 255, 255, 255);
        SetSolid(r, "BgComboSelectedBrush", 221, 241, 254);
        SetSolid(r, "BgBadgeBrush", 224, 243, 255);
        SetSolid(r, "BorderBadgeBrush", 155, 214, 250);
        SetSolid(r, "BgBatteryPillBrush", 237, 241, 247);
        SetSolid(r, "BgInspectorBrush", 246, 248, 252);
        SetSolid(r, "BgInspectorItemBrush", 255, 255, 255);
        SetSolid(r, "BgInputBrush", 255, 255, 255);
        SetSolid(r, "BgSliderTrackBrush", 211, 220, 235);
        SetSolid(r, "BgSliderThumbBrush", 255, 255, 255);
        SetSolid(r, "BgToggleTrackOffBrush", 203, 213, 229);
        SetSolid(r, "BgToggleThumbOffBrush", 255, 255, 255);
        SetSolid(r, "BgCheckBoxOffBrush", 255, 255, 255);
        SetSolid(r, "BorderCheckBoxOffBrush", 169, 182, 204);

        SetSolid(r, "CyanBrush", 0, 149, 232);
        SetSolid(r, "CyanBrightBrush", 0, 138, 216);
        SetSolid(r, "MintBrush", 0, 168, 122);
        SetSolid(r, "WarningBrush", 217, 119, 6);
        SetSolid(r, "HexTextBrush", 11, 90, 148);
        SetSolid(r, "TextPrimaryBrush", 17, 24, 39);
        SetSolid(r, "TextSecondaryBrush", 91, 103, 125);
        SetSolid(r, "BorderBrushSubtle", 220, 227, 238);
    }

    private static void SetSolid(ResourceDictionary r, string key, byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        r[key] = brush;
    }

    private static void SetGradient(ResourceDictionary r, string key, Color start, Color end)
    {
        var brush = new LinearGradientBrush(start, end, new Point(0, 0), new Point(1, 1));
        brush.Freeze();
        r[key] = brush;
    }
}
