# Getting Started

This guide covers building, running, and pairing **Soundcore Control** on Windows.

## Requirements

- **Operating System**: Windows 10 (1809+) or Windows 11
- **Runtime / SDK**: [.NET 11 SDK](https://dotnet.microsoft.com/) (`net11.0-windows`) or Visual Studio with the **.NET desktop development** workload (no external NuGet packages required)
- **Hardware**: Bluetooth-enabled PC (or use the built-in Demo Simulator profiles without physical headphones)

## Building & Running

### Visual Studio
1. Open `soundcore.slnx` in Visual Studio.
2. Select the `SoundcoreControl` startup project (`Debug` or `Release`).
3. Press **F5** (or **Ctrl+F5**) to launch.

### Command Line
```powershell
dotnet build SoundcoreControl.csproj -c Release
.\bin\Release\net11.0-windows\SoundcoreControl.exe
```

To run the built-in non-GUI verification suite (packet framing, checksums, presets, P/Invoke struct marshaling, and XAML instantiation):

```powershell
.\bin\Release\net11.0-windows\SoundcoreControl.exe --self-test
```

## Pairing & Connecting Soundcore Headphones

1. Put your Soundcore headphones or earbuds into pairing mode and pair them in **Windows Settings → Bluetooth & devices**.
2. Launch **Soundcore Control**. On startup, `WindowsBluetoothService` scans paired Windows Bluetooth devices, matches Soundcore models automatically, and attempts an RFCOMM handshake (`01 01` → `09 FF`).
3. Look at the status banner on the **Home** card:
   - **Green (`RFCOMM Control Active`)**: Live bidirectional control is connected. Battery %, firmware version, ANC, EQ, and controls sync directly with the headphones.
   - **Amber (`Audio Only`)**: Windows audio is connected, but the RFCOMM control channel is unavailable.

> **Multipoint tip:** Soundcore headsets only allow **one** control app to hold the RFCOMM control socket at a time. If your headphones are simultaneously connected to your phone via Multipoint, close the official Soundcore mobile app on your phone and click **Connect** in Windows.

## Supported Hardware Profiles

Profiles in [`Models/DeviceModels.cs`](../Models/DeviceModels.cs):

| Model ID | Model Name | Form Factor | Adaptive ANC | Scene ANC | Wind Noise Reduction | Spatial Audio | Wear Detection |
| :--- | :--- | :--- | :---: | :---: | :---: | :---: | :---: |
| `A3035` | **Space One** | Over-ear | ✓ | — | ✓ | — | ✓ |
| `A3040` | **Space Q45** | Over-ear | ✓ | — | ✓ | — | ✓ |
| `A3028` | **Life Q30** | Over-ear | — | ✓ | — | — | — |
| `A3027` | **Life Q35** | Over-ear | — | ✓ | — | — | ✓ |
| `A3062` | **Space One Pro** | Over-ear | ✓ | — | ✓ | ✓ | ✓ |
| `A3947` | **Liberty 4 NC** | Earbuds | ✓ | ✓ | ✓ | ✓ | ✓ |
| `A3936` | **Space A40** | Earbuds | ✓ | — | ✓ | — | — |
