using System.IO;
using System.Text.Json;
using SoundcoreControl.Models;

namespace SoundcoreControl.Services;

public sealed class PersistedAppSettings
{
    public string SelectedModelId { get; set; } = "A3040";
    public AmbientSoundMode AmbientMode { get; set; } = AmbientSoundMode.NoiseCancellation;
    public AncSubMode AncSubMode { get; set; } = AncSubMode.Adaptive;
    public int AncLevel { get; set; } = 4;
    public TransparencySubMode TransparencySubMode { get; set; } = TransparencySubMode.FullyTransparent;
    public int TransparencyLevel { get; set; } = 4;
    public bool WindNoiseReduction { get; set; }
    public string SelectedPresetId { get; set; } = "signature";
    public bool BassUpEnabled { get; set; }
    public SpatialAudioMode SpatialAudio { get; set; } = SpatialAudioMode.Off;
    public bool WearDetection { get; set; } = true;
    public bool GamingMode { get; set; }
    public bool TouchTone { get; set; } = true;
    public bool VoicePrompt { get; set; } = true;
    public bool PressOnceCycleAnc { get; set; } = true;
    public bool PressOnceCycleNormal { get; set; } = true;
    public bool PressOnceCycleTransparency { get; set; } = true;
    public bool PressTwiceBassUp { get; set; } = true;
    public int AutoPowerOffMinutes { get; set; } = 30;
    public int SafeVolumeLimitDb { get; set; } = 95;
    public bool SafeVolumeEnabled { get; set; }
    public bool MinimizeToTray { get; set; } = true;
    public AppThemeMode ThemeMode { get; set; } = AppThemeMode.System;
    public TouchGestureMapping TouchGestures { get; set; } = new();
    public List<EqPreset> CustomPresets { get; set; } = [];
}

public static class SettingsPersistenceService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "SoundcoreControl",
        "settings.json");

    public static PersistedAppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                string json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<PersistedAppSettings>(json, JsonOptions) ?? new PersistedAppSettings();
            }
        }
        catch
        {
            // Ignore malformed file and return defaults.
        }
        return new PersistedAppSettings();
    }

    public static void Save(PersistedAppSettings settings)
    {
        try
        {
            string? dir = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings, JsonOptions));
        }
        catch
        {
            // Best-effort persistence.
        }
    }
}
