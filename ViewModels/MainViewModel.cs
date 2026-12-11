using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using SoundcoreControl.Models;
using SoundcoreControl.Services;

namespace SoundcoreControl.ViewModels;

public sealed class EqBandItem : ObservableObject
{
    private double _gainDb;
    private readonly Action<int, double> _onChanged;

    public EqBandItem(int index, string frequencyLabel, double initialDb, Action<int, double> onChanged)
    {
        Index = index;
        FrequencyLabel = frequencyLabel;
        _gainDb = initialDb;
        _onChanged = onChanged;
    }

    public int Index { get; }
    public string FrequencyLabel { get; }

    public double GainDb
    {
        get => _gainDb;
        set
        {
            double clamped = Math.Round(Math.Clamp(value, -6.0, 6.0), 1);
            if (SetProperty(ref _gainDb, clamped))
            {
                OnPropertyChanged(nameof(GainText));
                _onChanged(Index, clamped);
            }
        }
    }

    public string GainText => _gainDb > 0 ? $"+{_gainDb:0.0} dB" : $"{_gainDb:0.0} dB";

    public void SetSilent(double value)
    {
        double clamped = Math.Round(Math.Clamp(value, -6.0, 6.0), 1);
        if (SetProperty(ref _gainDb, clamped, nameof(GainDb)))
        {
            OnPropertyChanged(nameof(GainText));
        }
    }
}

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly WindowsBluetoothService _bluetoothService = new();
    private bool _suppressPresetSync;
    private bool _isCustomCurveActive;
    private byte? _preferredEqCommand;
    private CancellationTokenSource? _eqDebounceCts;
    private CancellationTokenSource? _eqProbeCts;
    private CancellationTokenSource? _eqStateVerificationCts;
    private DateTime _lastEqPacketSentUtc = DateTime.MinValue;

    private SoundcoreDeviceProfile _activeProfile;
    private bool _hasManualProfileSelection;
    private AmbientSoundMode _ambientMode;
    private AncSubMode _ancSubMode;
    private int _ancLevel;
    private TransparencySubMode _transparencySubMode;
    private int _transparencyLevel;
    private bool _windNoiseReduction;
    private EqPreset _selectedPreset;
    private bool _bassUpEnabled;
    private SpatialAudioMode _spatialAudio;
    private bool _wearDetection;
    private bool _gamingMode;
    private bool _touchTone;
    private bool _voicePrompt;
    private bool _pressOnceCycleAnc;
    private bool _pressOnceCycleNormal;
    private bool _pressOnceCycleTransparency;
    private bool _pressTwiceBassUp;
    private int _autoPowerOffMinutes;
    private int _safeVolumeLimitDb;
    private bool _safeVolumeEnabled;
    private bool _minimizeToTray;
    private AppThemeMode _themeMode;
    private bool _isRingingDevice;
    private bool _isScanningBluetooth;
    private bool _isLiveBluetoothConnected;
    private string _connectionBadgeText = "Demo Simulator";
    private string _statusToast = "Ready";
    private string _newCustomPresetName = "My Custom EQ";
    private int _leftBattery;
    private int _rightBattery;
    private int _caseBattery;
    private int _activeNavIndex; // 0 = Home, 1 = Sound Effects (EQ), 2 = Controls, 3 = Device & Bluetooth
    private bool _isProtocolDrawerOpen;
    private BluetoothDiscoveredDevice? _selectedBluetoothDevice;
    private BluetoothDiscoveredDevice? _detectedSoundcoreDevice;
    private string _activeFirmwareVersion = "";
    private bool _isBluetoothAudioDetected;

    public MainViewModel()
    {
        var saved = SettingsPersistenceService.Load();

        _activeProfile = SoundcoreDeviceProfile.Catalog.FirstOrDefault(p => p.ModelId == saved.SelectedModelId)
                         ?? SoundcoreDeviceProfile.Catalog[0];

        _ambientMode = saved.AmbientMode;
        _ancSubMode = saved.AncSubMode == AncSubMode.Manual ? AncSubMode.Manual : AncSubMode.Adaptive;
        _ancLevel = Math.Clamp(saved.AncLevel, 1, 5);
        _transparencySubMode = saved.TransparencySubMode;
        _transparencyLevel = Math.Clamp(saved.TransparencyLevel, 1, 5);
        _windNoiseReduction = saved.WindNoiseReduction;
        _bassUpEnabled = _activeProfile.SupportsBassUp && saved.BassUpEnabled;
        _spatialAudio = _activeProfile.SupportsSpatialAudio ? saved.SpatialAudio : SpatialAudioMode.Off;
        _wearDetection = _activeProfile.SupportsWearDetection && saved.WearDetection;
        _gamingMode = _activeProfile.SupportsGamingMode && saved.GamingMode;
        _touchTone = saved.TouchTone;
        _voicePrompt = saved.VoicePrompt;
        _pressOnceCycleAnc = saved.PressOnceCycleAnc;
        _pressOnceCycleNormal = saved.PressOnceCycleNormal;
        _pressOnceCycleTransparency = saved.PressOnceCycleTransparency;
        _pressTwiceBassUp = saved.PressTwiceBassUp;
        _autoPowerOffMinutes = saved.AutoPowerOffMinutes;
        _safeVolumeLimitDb = Math.Clamp(saved.SafeVolumeLimitDb, 75, 100);
        _safeVolumeEnabled = saved.SafeVolumeEnabled;
        _minimizeToTray = saved.MinimizeToTray;
        _themeMode = Enum.IsDefined(saved.ThemeMode) ? saved.ThemeMode : AppThemeMode.System;
        TouchGestures = saved.TouchGestures ?? new TouchGestureMapping();

        ThemeService.ThemeApplied += OnServiceThemeApplied;
        ThemeService.Initialize(_themeMode);

        _leftBattery = _activeProfile.DefaultLeftBattery;
        _rightBattery = _activeProfile.DefaultRightBattery;
        _caseBattery = _activeProfile.DefaultCaseBattery;
        _activeFirmwareVersion = _activeProfile.FirmwareVersion;

        foreach (var preset in EqPresetCatalog.BuiltInPresets)
        {
            EqPresets.Add(preset.Clone());
        }
        foreach (var custom in saved.CustomPresets)
        {
            EqPresets.Add(custom.Clone());
        }

        _selectedPreset = EqPresets.FirstOrDefault(p => p.Id == saved.SelectedPresetId) ?? EqPresets[0];

        for (int i = 0; i < 8; i++)
        {
            double val = i < _selectedPreset.BandsDb.Length ? _selectedPreset.BandsDb[i] : 0.0;
            EqBands.Add(new EqBandItem(i, EqPresetCatalog.BandLabels[i], val, OnEqBandEdited));
        }

        PairedHostDevices.Add(new PairedHostDevice
        {
            DeviceName = Environment.MachineName,
            DeviceType = "Windows PC",
            IsConnected = true,
            IsActiveAudio = true
        });
        PairedHostDevices.Add(new PairedHostDevice
        {
            DeviceName = "Phone (Multipoint Standby)",
            DeviceType = "Mobile",
            IsConnected = true,
            IsActiveAudio = false
        });

        _bluetoothService.PacketLogged += OnPacketLogged;
        _bluetoothService.StateReceived += OnDeviceStateReceived;
        _bluetoothService.ConnectionStatusChanged += OnConnectionStatusChanged;

        SetAmbientModeCommand = new RelayCommand(p =>
        {
            if (p is AmbientSoundMode mode) AmbientMode = mode;
        });
        SetAncSubModeCommand = new RelayCommand(p =>
        {
            if (p is AncSubMode sub) AncSubMode = sub;
        });
        SetTransparencySubModeCommand = new RelayCommand(p =>
        {
            if (p is TransparencySubMode sub) TransparencySubMode = sub;
        });
        SetSpatialAudioCommand = new RelayCommand(p =>
        {
            if (p is SpatialAudioMode mode) SpatialAudio = mode;
        });
        SelectPresetCommand = new RelayCommand(p =>
        {
            if (p is EqPreset preset) SelectedPreset = preset;
        });
        SaveCustomPresetCommand = new RelayCommand(SaveCustomPreset);
        DeleteCustomPresetCommand = new RelayCommand(DeleteSelectedCustomPreset, () => SelectedPreset.IsCustom);
        ResetEqFlatCommand = new RelayCommand(ResetEqToFlat);
        ScanBluetoothCommand = new RelayCommand(async () => await ScanBluetoothAsync());
        SyncStateCommand = new RelayCommand(async () =>
        {
            await _bluetoothService.SendPacketAsync(SoundcoreProtocol.BuildGetStateRequest(), "Sync State (Manual)");
        }, () => IsLiveBluetoothConnected);
        ConnectBluetoothCommand = new RelayCommand(async () => await ConnectSelectedBluetoothAsync(), () => SelectedBluetoothDevice is not null);
        DisconnectBluetoothCommand = new RelayCommand(() => _bluetoothService.Disconnect(), () => IsLiveBluetoothConnected);
        ToggleRingDeviceCommand = new RelayCommand(ToggleRingDevice);
        SwitchNavCommand = new RelayCommand(p =>
        {
            if (p is int idx) ActiveNavIndex = idx;
            else if (p is string s && int.TryParse(s, out int parsed)) ActiveNavIndex = parsed;
        });
        ClearLogsCommand = new RelayCommand(() => ProtocolLogs.Clear());
        CopyLogsCommand = new RelayCommand(() =>
        {
            var lines = ProtocolLogs.Select(l => $"[{l.Timestamp:HH:mm:ss}] [{l.Direction}] {l.Summary}{(string.IsNullOrEmpty(l.HexPayload) ? "" : " | " + l.HexPayload)}");
            System.Windows.Clipboard.SetText(string.Join(Environment.NewLine, lines));
            StatusToast = "Copied RFCOMM Inspector logs to clipboard";
        });
        ApplyTouchControlsCommand = new RelayCommand(() =>
        {
            _ = _bluetoothService.SendPacketAsync(
                SoundcoreProtocol.BuildTouchControlsCommand(TouchGestures),
                "Updated Left/Right Touch Gestures");
            StatusToast = "Touch gesture mappings saved";
            PersistSettings();
        });
        SetThemeModeCommand = new RelayCommand(p =>
        {
            if (p is AppThemeMode mode) ThemeMode = mode;
        });
        CycleThemeModeCommand = new RelayCommand(() =>
        {
            ThemeMode = ThemeMode switch
            {
                AppThemeMode.System => AppThemeMode.Dark,
                AppThemeMode.Dark => AppThemeMode.Light,
                _ => AppThemeMode.System
            };
        });

        AddSystemLog($"Initialized Soundcore Control Center ({_activeProfile.DisplayName} Demo Profile)");
        _ = ScanBluetoothAsync();
    }

    public IReadOnlyList<SoundcoreDeviceProfile> DeviceCatalog => SoundcoreDeviceProfile.Catalog;
    public ObservableCollection<EqPreset> EqPresets { get; } = [];
    public ObservableCollection<EqBandItem> EqBands { get; } = [];
    public ObservableCollection<BluetoothDiscoveredDevice> DiscoveredDevices { get; } = [];
    public ObservableCollection<PairedHostDevice> PairedHostDevices { get; } = [];
    public ObservableCollection<ProtocolLogEntry> ProtocolLogs { get; } = [];
    public TouchGestureMapping TouchGestures { get; }

    public IReadOnlyList<ButtonGestureAction> AvailableGestureActions =>
        Enum.GetValues<ButtonGestureAction>()
            .Where(a => a != ButtonGestureAction.BassUpToggle || ActiveProfile.SupportsBassUp)
            .ToList();
    public IReadOnlyList<int> AutoPowerOffOptions { get; } = [10, 30, 60, 90, 0];

    public bool ShowSpatialOrBassUpCard => ActiveProfile.SupportsSpatialAudio || ActiveProfile.SupportsBassUp;

    public event Action? EqCurveVisualChanged;

    public SoundcoreDeviceProfile ActiveProfile
    {
        get => _activeProfile;
        set
        {
            if (SetProperty(ref _activeProfile, value))
            {
                _hasManualProfileSelection = true;
                if (!IsLiveBluetoothConnected)
                {
                    LeftBattery = value.DefaultLeftBattery;
                    RightBattery = value.DefaultRightBattery;
                    CaseBattery = value.DefaultCaseBattery;
                    ActiveFirmwareVersion = value.FirmwareVersion;
                }

                if (!value.SupportsBassUp && _bassUpEnabled)
                {
                    _bassUpEnabled = false;
                    OnPropertyChanged(nameof(BassUpEnabled));
                    EqCurveVisualChanged?.Invoke();
                }
                if (!value.SupportsGamingMode && _gamingMode)
                {
                    _gamingMode = false;
                    OnPropertyChanged(nameof(GamingMode));
                }
                if (!value.SupportsSpatialAudio && _spatialAudio != SpatialAudioMode.Off)
                {
                    _spatialAudio = SpatialAudioMode.Off;
                    OnPropertyChanged(nameof(SpatialAudio));
                }

                OnPropertyChanged(nameof(IsEarbuds));
                OnPropertyChanged(nameof(BatterySummaryText));
                OnPropertyChanged(nameof(ShowSpatialOrBassUpCard));
                OnPropertyChanged(nameof(AvailableGestureActions));
                PersistSettings();
                AddSystemLog($"Switched active hardware profile to {value.DisplayName} ({value.ModelId})");
            }
        }
    }

    public bool IsEarbuds => ActiveProfile.FormFactor == DeviceFormFactor.TrueWirelessEarbuds;
    public int LeftBattery { get => _leftBattery; set { if (SetProperty(ref _leftBattery, value)) OnPropertyChanged(nameof(BatterySummaryText)); } }
    public int RightBattery { get => _rightBattery; set { if (SetProperty(ref _rightBattery, value)) OnPropertyChanged(nameof(BatterySummaryText)); } }
    public int CaseBattery { get => _caseBattery; set { if (SetProperty(ref _caseBattery, value)) OnPropertyChanged(nameof(BatterySummaryText)); } }
    public string BatterySummaryText => IsEarbuds
        ? $"L {LeftBattery}%  •  R {RightBattery}%  •  Case {CaseBattery}%"
        : $"{LeftBattery}% Battery Remaining";

    public string ActiveCodecLabel => "Windows Audio";
    public string ActiveFirmwareVersion { get => _activeFirmwareVersion; set => SetProperty(ref _activeFirmwareVersion, value); }

    public int ActiveNavIndex
    {
        get => _activeNavIndex;
        set => SetProperty(ref _activeNavIndex, value);
    }

    public bool IsProtocolDrawerOpen
    {
        get => _isProtocolDrawerOpen;
        set => SetProperty(ref _isProtocolDrawerOpen, value);
    }

    public AmbientSoundMode AmbientMode
    {
        get => _ambientMode;
        set
        {
            if (SetProperty(ref _ambientMode, value))
            {
                OnPropertyChanged(nameof(IsAncActive));
                OnPropertyChanged(nameof(IsNormalActive));
                OnPropertyChanged(nameof(IsTransparencyActive));
                OnPropertyChanged(nameof(AmbientDescriptionText));
                SendAmbientPacket();
                PersistSettings();
            }
        }
    }

    public bool IsAncActive => AmbientMode == AmbientSoundMode.NoiseCancellation;
    public bool IsNormalActive => AmbientMode == AmbientSoundMode.Normal;
    public bool IsTransparencyActive => AmbientMode == AmbientSoundMode.Transparency;

    public AncSubMode AncSubMode
    {
        get => _ancSubMode;
        set
        {
            if (SetProperty(ref _ancSubMode, value))
            {
                OnPropertyChanged(nameof(IsManualAnc));
                OnPropertyChanged(nameof(AmbientDescriptionText));
                SendAmbientPacket();
                PersistSettings();
            }
        }
    }

    public bool IsManualAnc => AncSubMode == AncSubMode.Manual;

    public int AncLevel
    {
        get => _ancLevel;
        set
        {
            int clamped = Math.Clamp(value, 1, 5);
            if (SetProperty(ref _ancLevel, clamped))
            {
                OnPropertyChanged(nameof(AmbientDescriptionText));
                SendAmbientPacket();
                PersistSettings();
            }
        }
    }

    public TransparencySubMode TransparencySubMode
    {
        get => _transparencySubMode;
        set
        {
            if (SetProperty(ref _transparencySubMode, value))
            {
                OnPropertyChanged(nameof(AmbientDescriptionText));
                SendAmbientPacket();
                PersistSettings();
            }
        }
    }

    public int TransparencyLevel
    {
        get => _transparencyLevel;
        set
        {
            int clamped = Math.Clamp(value, 1, 5);
            if (SetProperty(ref _transparencyLevel, clamped))
            {
                OnPropertyChanged(nameof(AmbientDescriptionText));
                SendAmbientPacket();
                PersistSettings();
            }
        }
    }

    public bool WindNoiseReduction
    {
        get => _windNoiseReduction;
        set
        {
            if (SetProperty(ref _windNoiseReduction, value))
            {
                _ = _bluetoothService.SendPacketAsync(
                    SoundcoreProtocol.BuildWindNoiseCommand(value),
                    $"Wind Noise Reduction -> {(value ? "ON" : "OFF")}");
                PersistSettings();
            }
        }
    }

    public string AmbientDescriptionText => AmbientMode switch
    {
        AmbientSoundMode.NoiseCancellation => AncSubMode switch
        {
            AncSubMode.Adaptive => "Adaptive ANC automatically adjusts to ambient noise",
            AncSubMode.Manual => $"Manual Noise Cancellation • Level {AncLevel} of 5",
            AncSubMode.Transport => "Transport Mode • Targets low-frequency engine & road rumble",
            AncSubMode.Indoor => "Indoor Mode • Reduces voices & mid-frequency office hum",
            AncSubMode.Outdoor => "Outdoor Mode • Balanced street & traffic noise reduction",
            _ => "Noise Cancellation Active"
        },
        AmbientSoundMode.Transparency => $"Custom Transparency Mode • Level {TransparencyLevel} of 5",
        _ => "Normal Mode • Ambient microphones disabled to maximize battery"
    };

    public EqPreset SelectedPreset
    {
        get => _selectedPreset;
        set
        {
            if (SetProperty(ref _selectedPreset, value))
            {
                _isCustomCurveActive = value.IsCustom;
                _eqDebounceCts?.Cancel();

                _suppressPresetSync = true;
                for (int i = 0; i < 8; i++)
                {
                    EqBands[i].SetSilent(i < value.BandsDb.Length ? value.BandsDb[i] : 0.0);
                }
                _suppressPresetSync = false;

                EqCurveVisualChanged?.Invoke();
                SendEqPacket();
                PersistSettings();
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public double[] CurrentBandValues => EqBands.Select(b => b.GainDb).ToArray();

    public bool BassUpEnabled
    {
        get => _bassUpEnabled;
        set
        {
            if (SetProperty(ref _bassUpEnabled, value))
            {
                SendEqPacket();
                EqCurveVisualChanged?.Invoke();
                PersistSettings();
            }
        }
    }

    public SpatialAudioMode SpatialAudio
    {
        get => _spatialAudio;
        set
        {
            if (SetProperty(ref _spatialAudio, value))
            {
                _ = _bluetoothService.SendPacketAsync(
                    SoundcoreProtocol.BuildSpatialAudioCommand(value),
                    $"Spatial Audio -> {value}");
                PersistSettings();
            }
        }
    }

    public bool WearDetection
    {
        get => _wearDetection;
        set
        {
            if (SetProperty(ref _wearDetection, value))
            {
                _ = _bluetoothService.SendPacketAsync(
                    SoundcoreProtocol.BuildWearDetectionCommand(value),
                    $"Wearing Detection -> {(value ? "ON" : "OFF")}");
                PersistSettings();
            }
        }
    }

    public bool GamingMode
    {
        get => _gamingMode;
        set
        {
            if (SetProperty(ref _gamingMode, value))
            {
                _ = _bluetoothService.SendPacketAsync(
                    SoundcoreProtocol.BuildGamingModeCommand(value),
                    $"Gaming Low-Latency -> {(value ? "ON" : "OFF")}");
                PersistSettings();
            }
        }
    }

    public bool TouchTone
    {
        get => _touchTone;
        set
        {
            if (SetProperty(ref _touchTone, value))
            {
                _ = _bluetoothService.SendPacketAsync(
                    SoundcoreProtocol.BuildTouchToneCommand(value),
                    $"Touch Tone -> {(value ? "ON" : "OFF")}");
                PersistSettings();
            }
        }
    }

    public bool VoicePrompt
    {
        get => _voicePrompt;
        set
        {
            if (SetProperty(ref _voicePrompt, value))
            {
                PersistSettings();
            }
        }
    }

    public bool PressOnceCycleAnc
    {
        get => _pressOnceCycleAnc;
        set
        {
            if (SetProperty(ref _pressOnceCycleAnc, value))
            {
                SendNcButtonControlsPacket();
                PersistSettings();
            }
        }
    }

    public bool PressOnceCycleNormal
    {
        get => _pressOnceCycleNormal;
        set
        {
            if (SetProperty(ref _pressOnceCycleNormal, value))
            {
                SendNcButtonControlsPacket();
                PersistSettings();
            }
        }
    }

    public bool PressOnceCycleTransparency
    {
        get => _pressOnceCycleTransparency;
        set
        {
            if (SetProperty(ref _pressOnceCycleTransparency, value))
            {
                SendNcButtonControlsPacket();
                PersistSettings();
            }
        }
    }

    public bool PressTwiceBassUp
    {
        get => _pressTwiceBassUp;
        set
        {
            if (SetProperty(ref _pressTwiceBassUp, value))
            {
                SendNcButtonControlsPacket();
                PersistSettings();
            }
        }
    }

    private void SendNcButtonControlsPacket()
    {
        var pkt = SoundcoreProtocol.BuildNcButtonControlsCommand(
            PressOnceCycleAnc,
            PressOnceCycleNormal,
            PressOnceCycleTransparency,
            PressTwiceBassUp);

        var modes = new List<string>(3);
        if (PressOnceCycleAnc) modes.Add("ANC");
        if (PressOnceCycleNormal) modes.Add("Normal");
        if (PressOnceCycleTransparency) modes.Add("Transparency");
        string cycleLabel = modes.Count > 0 ? string.Join("/", modes) : "None";

        _ = _bluetoothService.SendPacketAsync(
            pkt,
            $"Controls -> 1x:[{cycleLabel}] 2x:[BassUp {(PressTwiceBassUp ? "ON" : "OFF")}]");
    }

    public int AutoPowerOffMinutes
    {
        get => _autoPowerOffMinutes;
        set
        {
            if (SetProperty(ref _autoPowerOffMinutes, value))
            {
                _ = _bluetoothService.SendPacketAsync(
                    SoundcoreProtocol.BuildAutoPowerOffCommand(value),
                    $"Auto Power Off -> {(value == 0 ? "Never" : $"{value} min")}");
                PersistSettings();
            }
        }
    }

    public int SafeVolumeLimitDb
    {
        get => _safeVolumeLimitDb;
        set
        {
            int clamped = Math.Clamp(value, 75, 100);
            if (SetProperty(ref _safeVolumeLimitDb, clamped))
            {
                PersistSettings();
            }
        }
    }

    public bool SafeVolumeEnabled
    {
        get => _safeVolumeEnabled;
        set
        {
            if (SetProperty(ref _safeVolumeEnabled, value))
            {
                PersistSettings();
            }
        }
    }

    public bool MinimizeToTray
    {
        get => _minimizeToTray;
        set
        {
            if (SetProperty(ref _minimizeToTray, value))
            {
                PersistSettings();
            }
        }
    }

    public AppThemeMode ThemeMode
    {
        get => _themeMode;
        set
        {
            if (SetProperty(ref _themeMode, value))
            {
                ThemeService.ApplyTheme(value);
                OnPropertyChanged(nameof(IsLightTheme));
                OnPropertyChanged(nameof(ThemeModeButtonLabel));
                PersistSettings();
            }
        }
    }

    public bool IsLightTheme => ThemeService.IsCurrentlyLight;
    public string ThemeModeButtonLabel => $"Theme: {ThemeMode}";

    private void OnServiceThemeApplied(bool _)
    {
        OnPropertyChanged(nameof(IsLightTheme));
        OnPropertyChanged(nameof(ThemeModeButtonLabel));
    }

    public bool IsRingingDevice
    {
        get => _isRingingDevice;
        set => SetProperty(ref _isRingingDevice, value);
    }

    public bool IsScanningBluetooth
    {
        get => _isScanningBluetooth;
        set => SetProperty(ref _isScanningBluetooth, value);
    }

    public bool IsLiveBluetoothConnected
    {
        get => _isLiveBluetoothConnected;
        set
        {
            if (SetProperty(ref _isLiveBluetoothConnected, value))
            {
                OnPropertyChanged(nameof(DetectedDeviceBannerText));
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public string ConnectionBadgeText
    {
        get => _connectionBadgeText;
        set => SetProperty(ref _connectionBadgeText, value);
    }

    public string StatusToast
    {
        get => _statusToast;
        set => SetProperty(ref _statusToast, value);
    }

    public string NewCustomPresetName
    {
        get => _newCustomPresetName;
        set => SetProperty(ref _newCustomPresetName, value);
    }

    public BluetoothDiscoveredDevice? SelectedBluetoothDevice
    {
        get => _selectedBluetoothDevice;
        set
        {
            if (SetProperty(ref _selectedBluetoothDevice, value))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public BluetoothDiscoveredDevice? DetectedSoundcoreDevice
    {
        get => _detectedSoundcoreDevice;
        set
        {
            if (SetProperty(ref _detectedSoundcoreDevice, value))
            {
                OnPropertyChanged(nameof(HasDetectedSoundcoreDevice));
                OnPropertyChanged(nameof(DetectedDeviceBannerText));
            }
        }
    }

    public bool HasDetectedSoundcoreDevice => DetectedSoundcoreDevice is not null;

    public bool IsBluetoothAudioDetected
    {
        get => _isBluetoothAudioDetected;
        set => SetProperty(ref _isBluetoothAudioDetected, value);
    }

    private string _lastConnectError = "";

    public string LastConnectError
    {
        get => _lastConnectError;
        set
        {
            if (SetProperty(ref _lastConnectError, value))
            {
                OnPropertyChanged(nameof(DetectedDeviceBannerText));
            }
        }
    }

    public string DetectedDeviceBannerText => DetectedSoundcoreDevice is null
        ? "No Soundcore Bluetooth headset detected • Demo Simulator active"
        : IsLiveBluetoothConnected
            ? $"RFCOMM Control Active: {DetectedSoundcoreDevice.Name} ({DetectedSoundcoreDevice.FormattedAddress})"
            : !string.IsNullOrWhiteSpace(LastConnectError)
                ? $"Audio Only (Control Not Linked): {LastConnectError}"
                : $"Windows Audio Connected: {DetectedSoundcoreDevice.Name} • Click Connect for RFCOMM control";

    public ICommand SetAmbientModeCommand { get; }
    public ICommand SetAncSubModeCommand { get; }
    public ICommand SetTransparencySubModeCommand { get; }
    public ICommand SetSpatialAudioCommand { get; }
    public ICommand SelectPresetCommand { get; }
    public ICommand SaveCustomPresetCommand { get; }
    public ICommand DeleteCustomPresetCommand { get; }
    public ICommand ResetEqFlatCommand { get; }
    public ICommand ScanBluetoothCommand { get; }
    public ICommand SyncStateCommand { get; }
    public ICommand ConnectBluetoothCommand { get; }
    public ICommand DisconnectBluetoothCommand { get; }
    public ICommand ToggleRingDeviceCommand { get; }
    public ICommand SwitchNavCommand { get; }
    public ICommand ClearLogsCommand { get; }
    public ICommand CopyLogsCommand { get; }
    public ICommand ApplyTouchControlsCommand { get; }
    public ICommand SetThemeModeCommand { get; }
    public ICommand CycleThemeModeCommand { get; }

    public void UpdateEqBandFromCurve(int bandIndex, double dbValue)
    {
        if (bandIndex >= 0 && bandIndex < EqBands.Count)
        {
            EqBands[bandIndex].GainDb = dbValue;
        }
    }

    private void OnEqBandEdited(int bandIndex, double newDb)
    {
        if (_suppressPresetSync) return;

        _isCustomCurveActive = true;
        if (SelectedPreset.IsCustom)
        {
            SelectedPreset.BandsDb[bandIndex] = newDb;
        }

        EqCurveVisualChanged?.Invoke();
        ScheduleDebouncedEqSend();
    }

    private void ScheduleDebouncedEqSend()
    {
        _eqDebounceCts?.Cancel();
        _eqDebounceCts?.Dispose();
        var cts = new CancellationTokenSource();
        _eqDebounceCts = cts;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(80, cts.Token);
                if (!cts.Token.IsCancellationRequested)
                {
                    await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        SendEqPacket();
                        PersistSettings();
                    });
                }
            }
            catch (OperationCanceledException)
            {
                // Superseded by newer slider movement.
            }
        });
    }

    private void SaveCustomPreset()
    {
        string name = string.IsNullOrWhiteSpace(NewCustomPresetName)
            ? $"Custom {EqPresets.Count(p => p.IsCustom) + 1}"
            : NewCustomPresetName.Trim();

        var custom = new EqPreset
        {
            Id = $"custom_{Guid.NewGuid():N}",
            Name = name,
            Category = "Custom",
            IsCustom = true,
            ProtocolPresetId = 0xFEFE,
            BandsDb = CurrentBandValues
        };

        EqPresets.Add(custom);
        SelectedPreset = custom;
        StatusToast = $"Saved custom EQ \"{name}\"";
        PersistSettings();
    }

    private void DeleteSelectedCustomPreset()
    {
        if (!SelectedPreset.IsCustom) return;
        var toRemove = SelectedPreset;
        SelectedPreset = EqPresets[0];
        EqPresets.Remove(toRemove);
        StatusToast = $"Deleted custom EQ \"{toRemove.Name}\"";
        PersistSettings();
    }

    private void ResetEqToFlat()
    {
        _eqDebounceCts?.Cancel();
        var flatPreset = EqPresets.FirstOrDefault(p => p.Id == "signature") ?? EqPresets[0];
        if (!ReferenceEquals(SelectedPreset, flatPreset))
        {
            SelectedPreset = flatPreset;
        }
        else
        {
            // If Signature was edited, restore its catalog curve and send its built-in
            // preset ID instead of sending an all-zero custom (0xFF) EQ profile.
            _isCustomCurveActive = false;
            _suppressPresetSync = true;
            for (int i = 0; i < EqBands.Count; i++)
            {
                EqBands[i].SetSilent(i < flatPreset.BandsDb.Length ? flatPreset.BandsDb[i] : 0.0);
            }
            _suppressPresetSync = false;

            EqCurveVisualChanged?.Invoke();
            SendEqPacket();
            PersistSettings();
        }

        StatusToast = "EQ reset to Soundcore Signature (flat)";
    }

    private void ToggleRingDevice()
    {
        IsRingingDevice = !IsRingingDevice;
        _ = _bluetoothService.SendPacketAsync(
            SoundcoreProtocol.BuildFindDeviceCommand(IsRingingDevice),
            IsRingingDevice ? "Find Device -> Ringing Tone ON" : "Find Device -> Stopped");
        StatusToast = IsRingingDevice ? "Playing locate tone on headphones..." : "Locate tone stopped";
    }

    public async Task ScanBluetoothAsync()
    {
        if (IsScanningBluetooth) return;
        IsScanningBluetooth = true;
        try
        {
            var found = await _bluetoothService.DiscoverPairedDevicesAsync();
            DiscoveredDevices.Clear();
            foreach (var d in found)
            {
                DiscoveredDevices.Add(d);
            }

            var bestSoundcore = DiscoveredDevices.FirstOrDefault(d => d.LooksLikeSoundcore && d.IsConnected)
                                ?? DiscoveredDevices.FirstOrDefault(d => d.LooksLikeSoundcore);

            SelectedBluetoothDevice = bestSoundcore ?? DiscoveredDevices.FirstOrDefault();
            DetectedSoundcoreDevice = bestSoundcore;
            IsBluetoothAudioDetected = bestSoundcore is { IsConnected: true };

            if (bestSoundcore is not null)
            {
                MatchAndApplyProfile(bestSoundcore.Name);

                if (!IsLiveBluetoothConnected)
                {
                    ConnectionBadgeText = bestSoundcore.IsConnected
                        ? bestSoundcore.Name
                        : $"{bestSoundcore.Name} (Paired)";

                    if (bestSoundcore.IsConnected && bestSoundcore.Address != 0)
                    {
                        await ConnectSelectedBluetoothAsync();
                        return;
                    }
                }
            }
            else if (!IsLiveBluetoothConnected)
            {
                ConnectionBadgeText = "Demo Simulator";
            }

            StatusToast = found.Count == 0
                ? "No paired Bluetooth audio devices detected • Demo Simulator active"
                : bestSoundcore is not null
                    ? $"Detected {bestSoundcore.Name} ({bestSoundcore.StatusLabel})"
                    : $"Found {found.Count} paired Bluetooth device(s)";
        }
        finally
        {
            IsScanningBluetooth = false;
        }
    }

    public async Task ConnectSelectedBluetoothAsync()
    {
        if (SelectedBluetoothDevice is null) return;
        StatusToast = $"Connecting to {SelectedBluetoothDevice.Name}...";
        var (success, message) = await _bluetoothService.ConnectAsync(SelectedBluetoothDevice);
        StatusToast = message;
        IsLiveBluetoothConnected = success;
        IsBluetoothAudioDetected = SelectedBluetoothDevice.IsConnected || success;

        if (success)
        {
            LastConnectError = "";
            DetectedSoundcoreDevice = SelectedBluetoothDevice;
            ConnectionBadgeText = $"RFCOMM • {SelectedBluetoothDevice.Name}";
            MatchAndApplyProfile(SelectedBluetoothDevice.Name);
        }
        else if (SelectedBluetoothDevice.LooksLikeSoundcore)
        {
            LastConnectError = message;
            ConnectionBadgeText = SelectedBluetoothDevice.IsConnected
                ? $"{SelectedBluetoothDevice.Name} (Audio Only)"
                : "Demo Simulator";
        }
        else
        {
            LastConnectError = message;
            ConnectionBadgeText = "Demo Simulator";
        }
        OnPropertyChanged(nameof(DetectedDeviceBannerText));
    }

    private void MatchAndApplyProfile(string deviceName)
    {
        var matched = SoundcoreDeviceProfile.Catalog
            .OrderByDescending(p => p.DisplayName.Length)
            .FirstOrDefault(p => deviceName.Contains(p.DisplayName, StringComparison.OrdinalIgnoreCase));

        if (matched is not null && !_hasManualProfileSelection)
        {
            ActiveProfile = matched;
        }
    }

    private void SendAmbientPacket()
    {
        var pkt = SoundcoreProtocol.BuildAmbientSoundCommand(
            AmbientMode,
            AncSubMode,
            AncLevel,
            TransparencySubMode,
            TransparencyLevel);

        string summary = AmbientMode switch
        {
            AmbientSoundMode.Transparency => $"Ambient -> Custom Transparency (L{TransparencyLevel})",
            AmbientSoundMode.NoiseCancellation => $"Ambient -> Noise Cancellation / {AncSubMode} (L{AncLevel})",
            _ => "Ambient -> Normal"
        };
        _ = _bluetoothService.SendPacketAsync(pkt, summary);
    }

    private void SendEqPacket()
    {
        _lastEqPacketSentUtc = DateTime.UtcNow;
        bool bassUp = ActiveProfile.SupportsBassUp && BassUpEnabled;
        // Space One state readback and the mobile editor expose eight EQ bands.
        int bandSlotCount = 8;
        ushort presetId = _isCustomCurveActive ? (ushort)0xFEFE : SelectedPreset.ProtocolPresetId;
        double[] bands = CurrentBandValues;
        string eqLabel = _isCustomCurveActive && !SelectedPreset.IsCustom
            ? "Custom (Edited)"
            : SelectedPreset.Name;
        string summary = $"EQ -> {eqLabel}{(bassUp ? " + BassUp" : "")} [0x{presetId:X4}]";

        if (ActiveProfile.ModelId == "A3035")
        {
            bool isCustom = _isCustomCurveActive || SelectedPreset.IsCustom;
            byte[] spaceOnePacket = SoundcoreProtocol.BuildSpaceOneEqualizerCommand(
                SelectedPreset.ProtocolPresetId,
                bands,
                bassUp,
                isCustom);
            string spaceOneSummary = $"EQ -> {eqLabel}{(bassUp ? " + BassUp" : "")} [{(isCustom ? "Custom" : $"0x{SelectedPreset.ProtocolPresetId:X4}")}] (03 87 Space One mobile format)";
            _ = SendSpaceOneEqAndVerifyAsync(spaceOnePacket, spaceOneSummary);
            return;
        }

        if (_preferredEqCommand == 0x83)
        {
            var drcPkt = SoundcoreProtocol.BuildEqualizerWithDrcCommand(presetId, bands, bassUp, bandSlotCount);
            _ = _bluetoothService.SendPacketAsync(drcPkt, $"{summary} (02 83 DRC)");
            return;
        }
        if (_preferredEqCommand == 0x81)
        {
            var eqPkt = SoundcoreProtocol.BuildEqualizerCommand(presetId, bands, bassUp, bandSlotCount);
            _ = _bluetoothService.SendPacketAsync(eqPkt, summary);
            return;
        }

        // Probe the legacy DRC command first for other device profiles.
        var firstPkt = SoundcoreProtocol.BuildEqualizerWithDrcCommand(presetId, bands, bassUp, bandSlotCount);
        _ = _bluetoothService.SendPacketAsync(firstPkt, $"{summary} (02 83 {bandSlotCount}-slot DRC)");

        if (IsLiveBluetoothConnected)
        {
            _eqProbeCts?.Cancel();
            _eqProbeCts?.Dispose();
            var probeCts = new CancellationTokenSource();
            _eqProbeCts = probeCts;

            _ = Task.Run(async () =>
            {
                try
                {
                    byte[][] fallbacks =
                    [
                        SoundcoreProtocol.BuildEqualizerCommand(presetId, bands, bassUp, bandSlotCount)
                    ];
                    string[] labels =
                    [
                        $"{summary} (02 81 {bandSlotCount}-slot)"
                    ];

                    for (int i = 0; i < fallbacks.Length; i++)
                    {
                        await Task.Delay(250, probeCts.Token);
                        if (probeCts.Token.IsCancellationRequested || _preferredEqCommand is not null || !IsLiveBluetoothConnected)
                            return;
                        await _bluetoothService.SendPacketAsync(fallbacks[i], labels[i]);
                    }
                }
                catch (OperationCanceledException)
                {
                    // Superseded or already acknowledged.
                }
            });
        }
    }

    private async Task SendSpaceOneEqAndVerifyAsync(byte[] packet, string summary)
    {
        _eqStateVerificationCts?.Cancel();
        var cts = new CancellationTokenSource();
        _eqStateVerificationCts = cts;

        try
        {
            bool sent = await _bluetoothService.SendPacketAsync(packet, summary);
            if (!sent || !IsLiveBluetoothConnected || cts.IsCancellationRequested)
            {
                return;
            }

            await Task.Delay(1200, cts.Token);
            if (!cts.IsCancellationRequested && IsLiveBluetoothConnected)
            {
                await _bluetoothService.SendPacketAsync(
                    SoundcoreProtocol.BuildGetStateRequest(),
                    "Verify EQ State (Space One)");
            }
        }
        catch (OperationCanceledException)
        {
            // A newer EQ edit will verify the latest curve instead.
        }
        finally
        {
            if (ReferenceEquals(_eqStateVerificationCts, cts))
            {
                _eqStateVerificationCts = null;
            }
            cts.Dispose();
        }
    }

    private void OnPacketLogged(ProtocolLogEntry entry)
    {
        WriteProtocolLogLine(entry);
        System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            ProtocolLogs.Insert(0, entry);
            while (ProtocolLogs.Count > 150)
            {
                ProtocolLogs.RemoveAt(ProtocolLogs.Count - 1);
            }
        });
    }

    private static void WriteProtocolLogLine(ProtocolLogEntry entry)
    {
        try
        {
            string line = $"[{entry.Timestamp:HH:mm:ss.fff}] [{entry.Direction}] {entry.Summary}{(string.IsNullOrEmpty(entry.HexPayload) ? "" : " | " + entry.HexPayload)}{Environment.NewLine}";
            string logPath = System.IO.Path.Combine(AppContext.BaseDirectory, "protocol.log");
            System.IO.File.AppendAllText(logPath, line);
        }
        catch
        {
            // Best-effort diagnostic logging.
        }
    }

    private void OnDeviceStateReceived(SoundcoreStateSnapshot snapshot)
    {
        System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            if (snapshot.LeftBatteryPercent.HasValue) LeftBattery = snapshot.LeftBatteryPercent.Value;
            if (snapshot.RightBatteryPercent.HasValue) RightBattery = snapshot.RightBatteryPercent.Value;
            if (snapshot.CaseBatteryPercent.HasValue) CaseBattery = snapshot.CaseBatteryPercent.Value;
            if (!string.IsNullOrEmpty(snapshot.FirmwareVersion)) ActiveFirmwareVersion = snapshot.FirmwareVersion;

            if (snapshot.AmbientMode.HasValue)
            {
                _ambientMode = snapshot.AmbientMode.Value;
                OnPropertyChanged(nameof(AmbientMode));
                OnPropertyChanged(nameof(IsAncActive));
                OnPropertyChanged(nameof(IsNormalActive));
                OnPropertyChanged(nameof(IsTransparencyActive));
                OnPropertyChanged(nameof(AmbientDescriptionText));
            }
            if (snapshot.EqAcknowledgedCommand.HasValue)
            {
                _preferredEqCommand = snapshot.EqAcknowledgedCommand.Value;
                _eqProbeCts?.Cancel();
            }
            bool recentlyChangedEq = DateTime.UtcNow - _lastEqPacketSentUtc < TimeSpan.FromSeconds(3);
            if (snapshot.EqBandsDb is { Length: 8 } && !recentlyChangedEq)
            {
                _suppressPresetSync = true;
                for (int i = 0; i < 8; i++)
                {
                    EqBands[i].SetSilent(snapshot.EqBandsDb[i]);
                }
                _suppressPresetSync = false;
                EqCurveVisualChanged?.Invoke();
            }
        });
    }

    private void OnConnectionStatusChanged(string status)
    {
        System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            IsLiveBluetoothConnected = _bluetoothService.IsConnected;
            ConnectionBadgeText = _bluetoothService.IsConnected
                ? _bluetoothService.ConnectedDevice?.Name ?? "Connected"
                : "Demo Simulator";
            StatusToast = status;
        });
    }

    private void AddSystemLog(string message)
    {
        ProtocolLogs.Insert(0, new ProtocolLogEntry
        {
            Timestamp = DateTime.Now,
            Direction = "SYS",
            Summary = message,
            HexPayload = ""
        });
    }

    public void PersistSettings()
    {
        var settings = new PersistedAppSettings
        {
            SelectedModelId = ActiveProfile.ModelId,
            AmbientMode = AmbientMode,
            AncSubMode = AncSubMode,
            AncLevel = AncLevel,
            TransparencySubMode = TransparencySubMode,
            TransparencyLevel = TransparencyLevel,
            WindNoiseReduction = WindNoiseReduction,
            SelectedPresetId = SelectedPreset.Id,
            BassUpEnabled = BassUpEnabled,
            SpatialAudio = SpatialAudio,
            WearDetection = WearDetection,
            GamingMode = GamingMode,
            TouchTone = TouchTone,
            VoicePrompt = VoicePrompt,
            PressOnceCycleAnc = PressOnceCycleAnc,
            PressOnceCycleNormal = PressOnceCycleNormal,
            PressOnceCycleTransparency = PressOnceCycleTransparency,
            PressTwiceBassUp = PressTwiceBassUp,
            AutoPowerOffMinutes = AutoPowerOffMinutes,
            SafeVolumeLimitDb = SafeVolumeLimitDb,
            SafeVolumeEnabled = SafeVolumeEnabled,
            MinimizeToTray = MinimizeToTray,
            ThemeMode = ThemeMode,
            TouchGestures = TouchGestures,
            CustomPresets = EqPresets.Where(p => p.IsCustom).Select(p => p.Clone()).ToList()
        };
        SettingsPersistenceService.Save(settings);
    }

    public void Dispose()
    {
        ThemeService.ThemeApplied -= OnServiceThemeApplied;
        ThemeService.Shutdown();
        _eqDebounceCts?.Cancel();
        _eqDebounceCts?.Dispose();
        _eqProbeCts?.Cancel();
        _eqProbeCts?.Dispose();
        _eqStateVerificationCts?.Cancel();
        _eqStateVerificationCts?.Dispose();
        _bluetoothService.Dispose();
    }
}
