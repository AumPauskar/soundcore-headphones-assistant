<p align="left">
  <img src="Assets/soundcore_logo.svg" alt="Soundcore Control Logo" width="56" />
</p>

# Soundcore Control for Windows

A native **C# / WPF** Windows desktop control center styled after the Soundcore mobile app for controlling Soundcore headphones and earbuds over Bluetooth RFCOMM.

## Features

- **Ambient Sound Control**: Switch between **Noise Cancellation** (**Adaptive** and **Manual** 1–5 strength slider, plus **Wind Noise Reduction**), **Normal**, and **Custom Transparency** (5-level slider).
- **8-Band Equalizer Studio**: Interactive Catmull-Rom spline EQ curve (`100Hz`–`12.8kHz`, `-6.0 dB` to `+6.0 dB`) with draggable curve nodes, synchronized vertical sliders, 23 built-in Soundcore presets, custom EQ save/delete, and Space One `03 87` EQ packet support.
- **Inline Controls**: Configure **Wearing Detection**, **Press Once** ambient mode cycling (**ANC / Normal / Transparency** checkboxes), and **Press Twice** (**BassUp On / Off**) directly from the Home dashboard.
- **Native Windows Bluetooth & Tray**: Automatic paired-device discovery (`BluetoothAPIs.dll`, `BTHPORT`/`BTHENUM`, WinMM audio endpoints), verified RFCOMM control (`0cf12d31-...`), Windows 11 dark titlebar, system tray quick switcher, and a live **RFCOMM Inspector** drawer.
- **Built-in Demo Simulator**: Explore every UI control and preset even when no physical Soundcore headset is connected.

## Documentation

- [Getting Started](docs/getting-started.md) — Requirements, building/running, pairing, and supported models
- [Architecture](docs/architecture.md) — Project structure, Bluetooth I/O loop, custom WPF controls, and local storage
- [Soundcore RFCOMM Protocol](docs/protocol.md) — Binary framing, UUIDs, Space One EQ (`03 87`), Ambient (`06 81`), and Inspector logs
- [Building & Publishing](docs/publishing.md) — Automated GitHub Releases workflow and Visual Studio / Microsoft Store packaging
- [Privacy Policy](docs/privacy.md) — Data handling, Bluetooth permissions, and local storage details

## Automated Releases

Every push to `main`, `v*` tag push, or manual workflow dispatch triggers [`.github/workflows/release.yml`](.github/workflows/release.yml) on `windows-latest` to build, run `--self-test`, and publish both a standalone `win-x64` **`.exe`** and a WiX **`.msi`** installer to **GitHub Releases**.
