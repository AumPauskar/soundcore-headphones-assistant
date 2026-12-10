# Soundcore RFCOMM Protocol

**Soundcore Control** communicates with headphones over Classic Bluetooth RFCOMM/SPP (`AF_BTH`, `BTHPROTO_RFCOMM`) using Soundcore's binary framing format.

## Frame Layout

### Outbound (Host → Headphones)
```text
[08 EE 00 00 00] [Group] [Command] [LenLo] [LenHi] [Payload...] [Checksum]
```
- **Header (`5` bytes)**: `08 EE 00 00 00`
- **Length (`2` bytes, little-endian)**: Total frame length in bytes (header + group/cmd + length + payload + checksum)
- **Checksum (`1` byte)**: 8-bit sum of all preceding bytes modulo 256 (`sum & 0xFF`)

### Inbound (Headphones → Host)
```text
[09 FF 00 00] [Status] [Group] [Command] [LenLo] [LenHi] [Payload...] [Checksum]
```
- **Status (`byte[4]`)**: `0x01` indicates success / acknowledgment; any other value is logged as a device NACK/status code.

## Service UUIDs

Soundcore headsets expose vendor-specific 128-bit RFCOMM UUIDs (`WindowsBluetoothService.KnownSoundcoreServiceUuids`), including:
- `0cf12d31-fac3-4553-bd80-d6832e7b3035` — Space One (`A3035` / `B3035`)
- `0cf12d31-fac3-4553-bd80-d6832e7a3040` — Space Q45 (`A3040`)
- `0cf12d31-fac3-4553-bd80-d6832e7a3062` — Space One Pro (`A3062`)
- `0cf12d31-fac3-4553-bd80-d6832e7a3028` — Life Q30 (`A3028`)
- `0cf12d31-fac3-4553-bd80-d6832e7a3027` — Life Q35 (`A3027`)
- `0cf12d31-fac3-4553-bd80-d6832e7a3947` — Liberty 4 NC (`A3947`)
- `0cf12d31-fac3-4553-bd80-d6832e7a3936` — Space A40 (`A3936`)

## Key Command Groups

| Group / Cmd | Purpose | Notes |
| :--- | :--- | :--- |
| `01 01` | **Get State / Sync** | Returns battery level (`frame[9]`), firmware version (`frame[11..15]`), and 8-band EQ values (`frame[34..41]`). |
| `01 86` | **Wearing Detection** | Payload `0x01` (ON) / `0x00` (OFF). |
| `01 8A` | **Auto Power Off** | Payload in minutes (`0` = Never). |
| `01 8C` | **Find Device** | Payload `0x01` (Ring) / `0x00` (Stop). |
| `02 81` / `02 83` | **Equalizer (Standard / DRC)** | 8-band gain encoded as `round(dB * 10 + 120)` (`60..180` for `-6.0..+6.0 dB`, `0x78` = `0.0 dB`). `0xFEFE` indicates Custom EQ. |
| `03 87` | **Space One (`A3035`) EQ** | 53-byte payload (`0x3F` total length) derived from Space One Android HCI captures (`0x7E7E` custom preset ID, 8 encoded bands, fixed device block, and 8 fitted tail bytes). |
| `04 81` | **NC Button Controls** | 2-byte payload `[cycleMask, doublePressBassUp]` (`0x01` ANC, `0x02` Normal, `0x04` Transparency). |
| `06 81` / `06 01` | **Ambient Sound Modes** | `0x00` ANC, `0x01` Transparency, `0x02` Normal. Manual ANC strength on Space One is inverted (`wire = 6 - uiLevel`, so UI `1..5` maps to `0x05..0x01`). |
| `06 85` | **Wind Noise Reduction** | Payload `0x01` (ON) / `0x00` (OFF). |

## RFCOMM Inspector & Logging

Toggle **RFCOMM Inspector** in the bottom-left sidebar to inspect live `[TX]`, `[RX]`, and `[SYS]` hex frames, or copy logs to the clipboard. All frames are also appended to `protocol.log` in the application directory.
