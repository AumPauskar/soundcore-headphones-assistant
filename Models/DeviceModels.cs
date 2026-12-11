namespace SoundcoreControl.Models;

public enum AmbientSoundMode
{
    NoiseCancellation = 0,
    Transparency = 1,
    Normal = 2
}

public enum AncSubMode
{
    Adaptive = 0,
    Manual = 1,
    Transport = 2,
    Indoor = 3,
    Outdoor = 4
}

public enum TransparencySubMode
{
    FullyTransparent = 0,
    VocalMode = 1
}

public enum SpatialAudioMode
{
    Off = 0,
    Music = 1,
    Movie = 2
}

public enum DeviceFormFactor
{
    OverEarHeadphones,
    TrueWirelessEarbuds
}

public enum AppThemeMode
{
    System = 0,
    Dark = 1,
    Light = 2
}

public enum ButtonGestureAction
{
    PlayPause,
    NextTrack,
    PreviousTrack,
    VolumeUp,
    VolumeDown,
    AmbientSoundCycle,
    VoiceAssistant,
    BassUpToggle,
    None
}

public sealed record SoundcoreDeviceProfile
{
    public required string ModelId { get; init; }
    public required string DisplayName { get; init; }
    public required string SeriesName { get; init; }
    public required DeviceFormFactor FormFactor { get; init; }
    public required string FirmwareVersion { get; init; }
    public required bool SupportsAdaptiveAnc { get; init; }
    public required bool SupportsSceneAnc { get; init; }
    public required bool SupportsWindNoiseReduction { get; init; }
    public required bool SupportsSpatialAudio { get; init; }
    public required bool SupportsWearDetection { get; init; }
    public required bool SupportsGamingMode { get; init; }
    public required bool SupportsBassUp { get; init; }
    public required int DefaultLeftBattery { get; init; }
    public required int DefaultRightBattery { get; init; }
    public required int DefaultCaseBattery { get; init; }

    public override string ToString() => DisplayName;

    public static IReadOnlyList<SoundcoreDeviceProfile> Catalog { get; } =
    [
        new SoundcoreDeviceProfile
        {
            ModelId = "A3035",
            DisplayName = "Space One",
            SeriesName = "Space Series",
            FormFactor = DeviceFormFactor.OverEarHeadphones,
            FirmwareVersion = "01.66",
            SupportsAdaptiveAnc = true,
            SupportsSceneAnc = false,
            SupportsWindNoiseReduction = true,
            SupportsSpatialAudio = false,
            SupportsWearDetection = true,
            SupportsGamingMode = false,
            SupportsBassUp = false,
            DefaultLeftBattery = 85,
            DefaultRightBattery = 85,
            DefaultCaseBattery = 0
        },
        new SoundcoreDeviceProfile
        {
            ModelId = "A3040",
            DisplayName = "Space Q45",
            SeriesName = "Space Series",
            FormFactor = DeviceFormFactor.OverEarHeadphones,
            FirmwareVersion = "03.24",
            SupportsAdaptiveAnc = true,
            SupportsSceneAnc = false,
            SupportsWindNoiseReduction = true,
            SupportsSpatialAudio = false,
            SupportsWearDetection = true,
            SupportsGamingMode = false,
            SupportsBassUp = false,
            DefaultLeftBattery = 84,
            DefaultRightBattery = 84,
            DefaultCaseBattery = 0
        },
        new SoundcoreDeviceProfile
        {
            ModelId = "A3028",
            DisplayName = "Life Q30",
            SeriesName = "Life Series",
            FormFactor = DeviceFormFactor.OverEarHeadphones,
            FirmwareVersion = "02.30",
            SupportsAdaptiveAnc = false,
            SupportsSceneAnc = true,
            SupportsWindNoiseReduction = false,
            SupportsSpatialAudio = false,
            SupportsWearDetection = false,
            SupportsGamingMode = false,
            SupportsBassUp = false,
            DefaultLeftBattery = 76,
            DefaultRightBattery = 76,
            DefaultCaseBattery = 0
        },
        new SoundcoreDeviceProfile
        {
            ModelId = "A3027",
            DisplayName = "Life Q35",
            SeriesName = "Life Series",
            FormFactor = DeviceFormFactor.OverEarHeadphones,
            FirmwareVersion = "02.10",
            SupportsAdaptiveAnc = false,
            SupportsSceneAnc = true,
            SupportsWindNoiseReduction = false,
            SupportsSpatialAudio = false,
            SupportsWearDetection = true,
            SupportsGamingMode = false,
            SupportsBassUp = false,
            DefaultLeftBattery = 80,
            DefaultRightBattery = 80,
            DefaultCaseBattery = 0
        },
        new SoundcoreDeviceProfile
        {
            ModelId = "A3062",
            DisplayName = "Space One Pro",
            SeriesName = "Space Series",
            FormFactor = DeviceFormFactor.OverEarHeadphones,
            FirmwareVersion = "04.12",
            SupportsAdaptiveAnc = true,
            SupportsSceneAnc = false,
            SupportsWindNoiseReduction = true,
            SupportsSpatialAudio = true,
            SupportsWearDetection = true,
            SupportsGamingMode = true,
            SupportsBassUp = true,
            DefaultLeftBattery = 92,
            DefaultRightBattery = 92,
            DefaultCaseBattery = 0
        },
        new SoundcoreDeviceProfile
        {
            ModelId = "A3947",
            DisplayName = "Liberty 4 NC",
            SeriesName = "Liberty Series",
            FormFactor = DeviceFormFactor.TrueWirelessEarbuds,
            FirmwareVersion = "04.88",
            SupportsAdaptiveAnc = true,
            SupportsSceneAnc = true,
            SupportsWindNoiseReduction = true,
            SupportsSpatialAudio = true,
            SupportsWearDetection = true,
            SupportsGamingMode = true,
            SupportsBassUp = false,
            DefaultLeftBattery = 88,
            DefaultRightBattery = 85,
            DefaultCaseBattery = 70
        },
        new SoundcoreDeviceProfile
        {
            ModelId = "A3936",
            DisplayName = "Space A40",
            SeriesName = "Space Series",
            FormFactor = DeviceFormFactor.TrueWirelessEarbuds,
            FirmwareVersion = "04.18",
            SupportsAdaptiveAnc = true,
            SupportsSceneAnc = false,
            SupportsWindNoiseReduction = true,
            SupportsSpatialAudio = false,
            SupportsWearDetection = false,
            SupportsGamingMode = true,
            SupportsBassUp = false,
            DefaultLeftBattery = 90,
            DefaultRightBattery = 88,
            DefaultCaseBattery = 75
        }
    ];
}

public sealed class BluetoothDiscoveredDevice
{
    public required string Name { get; init; }
    public required ulong Address { get; init; }
    public required string FormattedAddress { get; init; }
    public required bool IsConnected { get; init; }
    public required bool IsRemembered { get; init; }
    public required bool LooksLikeSoundcore { get; init; }
    public string StatusLabel => IsConnected ? "Paired • Connected" : IsRemembered ? "Paired" : "Discovered";
}

public sealed class TouchGestureMapping
{
    public ButtonGestureAction LeftSingleTap { get; set; } = ButtonGestureAction.VolumeDown;
    public ButtonGestureAction LeftDoubleTap { get; set; } = ButtonGestureAction.PreviousTrack;
    public ButtonGestureAction LeftHold2s { get; set; } = ButtonGestureAction.AmbientSoundCycle;
    public ButtonGestureAction RightSingleTap { get; set; } = ButtonGestureAction.VolumeUp;
    public ButtonGestureAction RightDoubleTap { get; set; } = ButtonGestureAction.PlayPause;
    public ButtonGestureAction RightHold2s { get; set; } = ButtonGestureAction.AmbientSoundCycle;
}

public sealed class PairedHostDevice
{
    public required string DeviceName { get; init; }
    public required string DeviceType { get; init; }
    public bool IsActiveAudio { get; set; }
    public bool IsConnected { get; set; }
}

public sealed class ProtocolLogEntry
{
    public required DateTime Timestamp { get; init; }
    public required string Direction { get; init; } // "TX", "RX", "SYS"
    public required string Summary { get; init; }
    public required string HexPayload { get; init; }
}
