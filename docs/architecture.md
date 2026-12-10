# Architecture

**Soundcore Control** is a native C# WPF application targeting `net11.0-windows` with zero third-party NuGet dependencies.

## Project Layout

```text
├── App.xaml / App.xaml.cs               # Application startup and --self-test runner
├── MainWindow.xaml / MainWindow.xaml.cs # Main shell, DWM dark titlebar, system tray NotifyIcon
├── Assets/
│   ├── app.ico                          # Windows app, taskbar, and system tray icon
│   └── soundcore_logo.svg               # Vector SVG brand logo
├── Controls/
│   ├── EqCurveCanvas.cs                 # Interactive 8-band Catmull-Rom spline EQ canvas
│   └── HeadphoneArtwork.cs              # Vector headphones/earbuds artwork with ambient aura
├── Converters/
│   └── CommonConverters.cs              # WPF value converters (visibility, enum, battery color, preset match)
├── Models/
│   ├── DeviceModels.cs                  # Device profiles, Bluetooth records, protocol log models
│   └── EqPresets.cs                     # 23 built-in Soundcore EQ presets + custom preset model
├── Services/
│   ├── SoundcoreProtocol.cs             # Binary frame builder, checksum, and inbound parser
│   ├── WindowsBluetoothService.cs       # Win32 Bluetooth discovery + Winsock AF_BTH RFCOMM loop
│   └── SettingsPersistenceService.cs    # JSON persistence in %AppData%\SoundcoreControl\settings.json
├── Themes/
│   └── SoundcoreTheme.xaml              # Dark palette, SoundcoreLogoGeometry, custom control styles
└── ViewModels/
    ├── ObservableObject.cs              # INotifyPropertyChanged base & RelayCommand
    └── MainViewModel.cs                 # UI state, debounced EQ updates, device sync, log capture
```

## Key Subsystems

### 1. Native Windows Bluetooth & RFCOMM (`Services/WindowsBluetoothService.cs`)
- **Discovery**: Enumerates paired/connected Bluetooth devices via `BluetoothAPIs.dll` (`BluetoothFindFirstDevice` / `BluetoothFindNextDevice`), with fallback MAC resolution from `HKLM\SYSTEM\CurrentControlSet\Services\BTHPORT\Parameters\Devices` and `HKLM\SYSTEM\CurrentControlSet\Enum\BTHENUM`, plus active audio endpoint names via `winmm.dll` (`waveOutGetNumDevs` / `waveOutGetDevCapsW`).
- **SDP & Channel Probing**: Queries `BluetoothEnumerateInstalledServices` for vendor UUIDs, tries known Soundcore RFCOMM UUIDs (`0cf12d31-fac3-4553-bd80-d6832e7b3035`, `0cf12d31-fac3-4553-bd80-d6832e7a3035`, etc.), and falls back to probing RFCOMM channels `1–30`. Every candidate socket is verified with a `01 01` state-request handshake expecting a `09 FF` response.
- **Single-Threaded `select()` I/O Loop**: Owns the `AF_BTH` Winsock socket on one background thread (`StartIoLoop`) using a `ConcurrentQueue` for outbound packets and Winsock `select()` (40 ms poll) for inbound reads, avoiding concurrent `send()`/`recv()` stalls on Windows `rfcomm.sys`.

### 2. Custom Controls (`Controls/`)
- **`EqCurveCanvas`**: Renders dB gridlines (`-6 dB` to `+6 dB`), a Catmull-Rom cubic Bezier curve through all 8 frequency nodes (`100Hz`–`12.8kHz`), gradient fill, and direct click-and-drag node editing (plus read-only preview mode for the Home card).
- **`HeadphoneArtwork`**: Vector illustration of over-ear headphones or true-wireless earbuds with an aura ring styled to the active `AmbientSoundMode`.

### 3. Windows Desktop Integration (`MainWindow.xaml.cs`)
- Enables the native Windows 11 dark titlebar via `DwmSetWindowAttribute` (`DWMWA_USE_IMMERSIVE_DARK_MODE`).
- Creates a `System.Windows.Forms.NotifyIcon` system tray icon with quick-switch menu items (**Noise Cancellation**, **Normal Mode**, **Transparency Mode**, **Open**, **Exit**) and optional minimize-to-tray behavior.

### 4. Local Settings Persistence (`Services/SettingsPersistenceService.cs`)
Saves selected device model, ANC/Transparency levels, EQ preset & custom EQ profiles, Wearing Detection, Press Once / Press Twice button actions, Safe Volume, Auto Power Off, and tray preferences to:

```text
%AppData%\SoundcoreControl\settings.json
```
