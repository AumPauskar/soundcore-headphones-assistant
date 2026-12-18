# Privacy Policy

**Last updated:** December 18, 2026  
**Publisher:** Aum Pauskar  
**Application:** soundcore headphones assistant (Soundcore Control)  
**Microsoft Store ID:** `9NJP9VJFD1XQ`

## Overview

**soundcore headphones assistant** is an open-source Windows desktop control utility for compatible Soundcore Bluetooth headphones and earbuds. We respect your privacy: the application operates offline on your device and does **not** collect, store remotely, sell, or share any personal data.

## Information We Access and Why

### 1. Bluetooth & Connected Audio Devices
- The application uses standard Windows Bluetooth APIs (`BluetoothAPIs.dll`, Windows Bluetooth registry device entries, Windows audio endpoint names, and Bluetooth RFCOMM sockets) **solely on your PC** to:
  - Discover Soundcore devices already paired with Windows.
  - Read device status (such as battery level, firmware version, ambient mode, EQ settings, and wearing detection state).
  - Send control commands (ANC/Transparency modes, EQ curves, button gesture options) directly from your PC to your headphones over Bluetooth RFCOMM.
- Bluetooth device names and addresses are never transmitted over the internet or shared with third parties. If you open the optional in-app **RFCOMM Inspector**, frame logs remain in memory only until cleared or copied by you via the **Copy** button.

### 2. Local App Settings
- Your preferences—including custom EQ profiles, selected theme mode (`System` / `Dark` / `Light`), tray minimization preference, safe volume settings, and selected headphone profile—are stored strictly on your local computer in `%AppData%\SoundcoreControl\settings.json` (or the app's packaged AppData location when installed from Microsoft Store).
- You can remove all saved preferences at any time by deleting that file or uninstalling the application.

## Data Collection, Analytics, and Third Parties
- **No telemetry or analytics:** The app makes no network requests and includes no advertising, tracking SDKs, or crash-reporting telemetry.
- **No account required:** You do not sign in or provide any email address, name, or location data to use the application.

## Children's Privacy
- Because the application does not collect personal information from anyone, it does not knowingly collect personal information from children.

## Changes to This Policy
- Any updates to this privacy policy will be published in this repository under [`docs/privacy.md`](https://github.com/AumPauskar/soundcore-headphones-assistant/blob/main/docs/privacy.md) with an updated revision date.

## Contact
- For privacy questions or support, please open an issue on the project repository:  
  <https://github.com/AumPauskar/soundcore-headphones-assistant/issues>
