using SoundcoreControl.Models;

namespace SoundcoreControl.Services;

public sealed record SoundcoreStateSnapshot
{
    public int? LeftBatteryPercent { get; init; }
    public int? RightBatteryPercent { get; init; }
    public int? CaseBatteryPercent { get; init; }
    public AmbientSoundMode? AmbientMode { get; init; }
    public AncSubMode? AncSubMode { get; init; }
    public int? AncLevel { get; init; }
    public TransparencySubMode? TransparencySubMode { get; init; }
    public double[]? EqBandsDb { get; init; }
    public byte? EqAcknowledgedCommand { get; init; }
    public string? FirmwareVersion { get; init; }
}

/// <summary>
/// Implements the Anker Soundcore RFCOMM / SPP binary command protocol
/// (outbound header 08 EE 00 00 00, inbound 09 FF 00 00 01, 8-bit sum mod 256 checksum).
/// </summary>
public static class SoundcoreProtocol
{
    private static readonly byte[] OutboundHeader = [0x08, 0xEE, 0x00, 0x00, 0x00];
    private static readonly byte[] InboundPrefix = [0x09, 0xFF, 0x00, 0x00];

    public static byte[] BuildPacket(byte group, byte command, params byte[] payload)
    {
        // Frame: [08 EE 00 00 00] [Group] [Command] [TotalLengthLo] [TotalLengthHi] [Payload...] [Checksum]
        int totalLength = OutboundHeader.Length + 4 + payload.Length + 1;
        var packet = new byte[totalLength];

        Buffer.BlockCopy(OutboundHeader, 0, packet, 0, OutboundHeader.Length);
        packet[5] = group;
        packet[6] = command;
        packet[7] = (byte)(totalLength & 0xFF);
        packet[8] = (byte)((totalLength >> 8) & 0xFF);

        if (payload.Length > 0)
        {
            Buffer.BlockCopy(payload, 0, packet, 9, payload.Length);
        }

        packet[^1] = ComputeChecksum(packet.AsSpan(0, totalLength - 1));
        return packet;
    }

    public static byte ComputeChecksum(ReadOnlySpan<byte> data)
    {
        int sum = 0;
        for (int i = 0; i < data.Length; i++)
        {
            sum += data[i];
        }
        return (byte)(sum & 0xFF);
    }

    public static byte[] BuildGetStateRequest() => BuildPacket(0x01, 0x01);

    public static byte[] BuildGetFirmwareRequest() => BuildPacket(0x01, 0x05);

    public static byte[] BuildAmbientSoundCommand(
        AmbientSoundMode mode,
        AncSubMode ancSubMode,
        int ancLevel,
        TransparencySubMode transparencySubMode,
        int transparencyLevel = 5)
    {
        byte modeByte = mode switch
        {
            AmbientSoundMode.NoiseCancellation => 0x00,
            AmbientSoundMode.Transparency => 0x01,
            _ => 0x02
        };

        // Soundcore manual ANC level on Space One is inverted (1 = max ANC, 5 = min ANC),
        // so map UI 1..5 (min..max) -> wire 5..1.
        byte invertedAncLevel = (byte)(6 - Math.Clamp(ancLevel, 1, 5));

        byte ancSettingByte = ancSubMode switch
        {
            AncSubMode.Transport => 0x00,
            AncSubMode.Outdoor => 0x01,
            AncSubMode.Indoor => 0x02,
            AncSubMode.Manual => invertedAncLevel,
            AncSubMode.Adaptive => 0x03,
            _ => 0x03
        };

        // Byte 11 selects the transparency profile (fully transparent or vocal); byte 12
        // carries its level. Preserve the selected profile when changing the slider.
        byte transByte = transparencySubMode == TransparencySubMode.VocalMode ? (byte)0x01 : (byte)0x00;

        byte customLevel = mode == AmbientSoundMode.Transparency
            ? (byte)Math.Clamp(transparencyLevel, 1, 5)
            : invertedAncLevel;

        return BuildPacket(0x06, 0x81, modeByte, ancSettingByte, transByte, customLevel);
    }

    public static byte[] BuildEqualizerCommand(ushort presetId, double[] bandsDb, bool bassUp, int bandSlotCount = 8)
    {
        // Soundcore EQ encoding: 120 (0x78) = 0.0 dB, step = 0.1 dB (range 60..180 for -6.0..+6.0 dB).
        // Space One (A3035) carries 9 slots in its 01 01 state packet (8 audible bands + 0x78 padding).
        int slots = Math.Clamp(bandSlotCount, 8, 10);
        var payload = new byte[2 + slots];
        payload[0] = (byte)(presetId & 0xFF);
        payload[1] = (byte)((presetId >> 8) & 0xFF);

        for (int i = 0; i < slots; i++)
        {
            double db = i < 8 && i < bandsDb.Length ? bandsDb[i] : 0.0;
            if (bassUp && i <= 1)
            {
                db = Math.Clamp(db + (i == 0 ? 3.0 : 1.5), -6.0, 6.0);
            }
            payload[2 + i] = (byte)Math.Clamp(Math.Round(db * 10.0 + 120.0), 60, 180);
        }

        return BuildPacket(0x02, 0x81, payload);
    }

    public static byte[] BuildEqualizerWithDrcCommand(ushort presetId, double[] bandsDb, bool bassUp, int bandSlotCount = 8)
    {
        int slots = Math.Clamp(bandSlotCount, 8, 10);
        var payload = new byte[2 + slots * 2];
        payload[0] = (byte)(presetId & 0xFF);
        payload[1] = (byte)((presetId >> 8) & 0xFF);

        for (int i = 0; i < slots; i++)
        {
            double db = i < 8 && i < bandsDb.Length ? bandsDb[i] : 0.0;
            if (bassUp && i <= 1)
            {
                db = Math.Clamp(db + (i == 0 ? 3.0 : 1.5), -6.0, 6.0);
            }
            byte bandByte = (byte)Math.Clamp(Math.Round(db * 10.0 + 120.0), 60, 180);
            payload[2 + i] = bandByte;
            payload[2 + slots + i] = 0x78; // Neutral DRC (120)
        }

        return BuildPacket(0x02, 0x83, payload);
    }

    public static byte[] BuildSpaceOneEqualizerCommand(ushort presetId, double[] bandsDb, bool bassUp, bool isCustom)
    {
        // Android's Space One RFCOMM capture uses a 53-byte payload (03 87, total
        // packet length 0x3F), with one 8-band curve and an EQ-dependent tail.
        byte[] payload = new byte[53];
        payload[0] = isCustom ? (byte)0x7E : (byte)(presetId & 0xFF);
        payload[1] = isCustom ? (byte)0x7E : (byte)(presetId >> 8);

        var encodedBands = new byte[8];
        for (int i = 0; i < encodedBands.Length; i++)
        {
            double db = i < bandsDb.Length ? bandsDb[i] : 0.0;
            if (bassUp && i <= 1)
            {
                db = Math.Clamp(db + (i == 0 ? 3.0 : 1.5), -6.0, 6.0);
            }
            encodedBands[i] = (byte)Math.Clamp(Math.Round(db * 10.0 + 120.0), 60, 180);
        }

        encodedBands.CopyTo(payload, 4);
        payload[12] = 0x78;

        // Constant Space One data block captured from the Android Soundcore app.
        byte[] fixedDeviceBlock = Convert.FromHexString(
            "50006E78787878783C3C3C3C7B7776788C9592963C3C7B7776788C");
        fixedDeviceBlock.CopyTo(payload, 15);

        // The Android app includes eight derived bytes after the fixed block.
        // This linear transform is fitted to the 21 curve updates in the supplied
        // HCI snoop capture. Inputs and outputs use 0x78 as neutral.
        ReadOnlySpan<double> intercept = [110.592, 114.137, 112.916, 111.686, 113.613, 112.669, 112.843, 107.836];
        double[,] transform =
        {
            { 0.115, -0.053,  0.016, -0.012,  0.012, -0.005,  0.012, -0.007 },
            {-0.056,  0.158, -0.062,  0.016, -0.006,  0.000, -0.002,  0.001 },
            { 0.019, -0.074,  0.162, -0.065,  0.026, -0.015,  0.004,  0.003 },
            {-0.009,  0.041, -0.079,  0.171, -0.075,  0.026,  0.004, -0.010 },
            { 0.005, -0.015,  0.020, -0.077,  0.180, -0.072,  0.014, -0.001 },
            {-0.003,  0.009, -0.015,  0.025, -0.068,  0.162, -0.057,  0.008 },
            { 0.008, -0.015,  0.006, -0.004,  0.028, -0.077,  0.168, -0.053 },
            { 0.001,  0.000,  0.002, -0.003, -0.003,  0.018, -0.065,  0.153 }
        };
        for (int output = 0; output < 8; output++)
        {
            double value = intercept[output];
            for (int input = 0; input < 8; input++)
            {
                value += transform[output, input] * encodedBands[input];
            }
            payload[42 + output] = (byte)Math.Clamp(Math.Round(value), 0, 255);
        }
        payload[50] = 0x78;

        return BuildPacket(0x03, 0x87, payload);
    }

    public static byte[] BuildWindNoiseCommand(bool enabled) =>
        BuildPacket(0x06, 0x85, enabled ? (byte)0x01 : (byte)0x00);

    public static byte[] BuildWearDetectionCommand(bool enabled) =>
        BuildPacket(0x01, 0x86, enabled ? (byte)0x01 : (byte)0x00);

    public static byte[] BuildGamingModeCommand(bool enabled) =>
        BuildPacket(0x01, 0x88, enabled ? (byte)0x01 : (byte)0x00);

    public static byte[] BuildSpatialAudioCommand(SpatialAudioMode mode) =>
        BuildPacket(0x0A, 0x81, (byte)mode);

    public static byte[] BuildAutoPowerOffCommand(int minutes) =>
        BuildPacket(0x01, 0x8A, (byte)Math.Clamp(minutes, 0, 255));

    public static byte[] BuildTouchToneCommand(bool enabled) =>
        BuildPacket(0x01, 0x83, enabled ? (byte)0x01 : (byte)0x00);

    public static byte[] BuildFindDeviceCommand(bool ringing) =>
        BuildPacket(0x01, 0x8C, ringing ? (byte)0x01 : (byte)0x00);

    public static byte[] BuildTouchControlsCommand(TouchGestureMapping mapping) =>
        BuildPacket(0x04, 0x81,
            (byte)mapping.LeftSingleTap,
            (byte)mapping.LeftDoubleTap,
            (byte)mapping.LeftHold2s,
            (byte)mapping.RightSingleTap,
            (byte)mapping.RightDoubleTap,
            (byte)mapping.RightHold2s);

    public static byte[] BuildNcButtonControlsCommand(
        bool cycleAnc,
        bool cycleNormal,
        bool cycleTransparency,
        bool pressTwiceBassUp)
    {
        byte cycleMask = 0;
        if (cycleAnc) cycleMask |= 0x01;
        if (cycleNormal) cycleMask |= 0x02;
        if (cycleTransparency) cycleMask |= 0x04;
        byte doublePressAction = pressTwiceBassUp ? (byte)0x01 : (byte)0x00;
        return BuildPacket(0x04, 0x81, cycleMask, doublePressAction);
    }

    public static bool TryParseInboundPacket(ReadOnlySpan<byte> frame, out SoundcoreStateSnapshot? snapshot, out string description)
    {
        snapshot = null;
        description = "Unknown frame";

        if (frame.Length < 10)
        {
            return false;
        }

        if (!frame[..4].SequenceEqual(InboundPrefix))
        {
            return false;
        }

        byte statusByte = frame[4];
        byte expectedChecksum = ComputeChecksum(frame[..^1]);
        if (expectedChecksum != frame[^1])
        {
            description = $"Checksum mismatch (expected {expectedChecksum:X2}, got {frame[^1]:X2})";
            return false;
        }

        byte group = frame[5];
        byte cmd = frame[6];

        if (statusByte != 0x01)
        {
            description = $"Device NACK/Status={statusByte:X2} for Group={group:X2} Cmd={cmd:X2}";
            return true;
        }

        // Ambient sound acknowledgment (10-byte ACK) or full state notification (13+ bytes)
        if (group == 0x06 && (cmd == 0x81 || cmd == 0x01))
        {
            if (frame.Length < 13)
            {
                description = "Ambient Sound Acknowledged (OK)";
                return true;
            }

            var ambientMode = frame[9] switch
            {
                0x00 => AmbientSoundMode.NoiseCancellation,
                0x01 => AmbientSoundMode.Transparency,
                _ => AmbientSoundMode.Normal
            };
            var ancSub = frame[10] switch
            {
                0x00 => AncSubMode.Transport,
                0x01 => AncSubMode.Outdoor,
                0x02 => AncSubMode.Indoor,
                0x03 => AncSubMode.Adaptive,
                _ => AncSubMode.Manual
            };
            var transSub = frame[11] == 0x01
                ? TransparencySubMode.VocalMode
                : TransparencySubMode.FullyTransparent;

            snapshot = new SoundcoreStateSnapshot
            {
                AmbientMode = ambientMode,
                AncSubMode = ancSub,
                AncLevel = 6 - Math.Clamp((int)frame[12], 1, 5),
                TransparencySubMode = transSub
            };
            description = $"Ambient State -> {ambientMode} ({ancSub})";
            return true;
        }

        // General state / battery response (01 01)
        if (group == 0x01 && cmd == 0x01 && frame.Length >= 12)
        {
            // Single-battery Soundcore headphones (Space One / Q30 / Q45):
            // frame[9] is battery level (0..5 -> 0%..100%) or direct percentage (6..100).
            int rawBat = frame[9];
            int batteryPct = rawBat <= 5 ? rawBat * 20 : Math.Clamp(rawBat, 0, 100);

            string? fw = null;
            if (frame.Length >= 16)
            {
                string candidate = System.Text.Encoding.ASCII.GetString(frame.Slice(11, 5));
                if (candidate.All(c => char.IsDigit(c) || c == '.'))
                {
                    fw = candidate;
                }
            }

            double[]? eqBands = null;
            if (frame.Length >= 42)
            {
                eqBands = new double[8];
                for (int i = 0; i < 8; i++)
                {
                    eqBands[i] = Math.Round((frame[34 + i] - 120) / 10.0, 1);
                }
            }

            snapshot = new SoundcoreStateSnapshot
            {
                LeftBatteryPercent = batteryPct,
                RightBatteryPercent = batteryPct,
                FirmwareVersion = fw,
                EqBandsDb = eqBands
            };
            string eqDescription = eqBands is null
                ? ""
                : $", EQ [{string.Join(", ", eqBands.Select(b => b.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)))}] dB";
            description = $"Device State Sync (Battery {batteryPct}%{(fw is not null ? $", FW {fw}" : "")}{eqDescription})";
            return true;
        }

        // EQ acknowledgment / confirmation (02 81 / 02 83 / 02 01)
        if ((group == 0x02 && (cmd == 0x81 || cmd == 0x83 || cmd == 0x01)) ||
            (group == 0x03 && cmd == 0x87))
        {
            double[]? parsedBands = null;
            if (frame.Length >= 19)
            {
                parsedBands = new double[8];
                for (int i = 0; i < 8; i++)
                {
                    parsedBands[i] = Math.Round((frame[11 + i] - 120) / 10.0, 1);
                }
            }
            snapshot = new SoundcoreStateSnapshot
            {
                EqBandsDb = parsedBands,
                EqAcknowledgedCommand = cmd
            };
            description = $"EQ Profile Acknowledged ({group:X2} {cmd:X2} OK)";
            return true;
        }

        description = $"Frame Group={group:X2} Cmd={cmd:X2}";
        return true;
    }

    public static string ToHex(ReadOnlySpan<byte> bytes) =>
        BitConverter.ToString(bytes.ToArray()).Replace('-', ' ');
}
