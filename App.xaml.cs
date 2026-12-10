using System.Windows;
using SoundcoreControl.Models;
using SoundcoreControl.Services;
using SoundcoreControl.ViewModels;

namespace SoundcoreControl;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Contains("--self-test", StringComparer.OrdinalIgnoreCase))
        {
            int code = RunSelfTest();
            Shutdown(code);
            return;
        }

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }

    private static int RunSelfTest()
    {
        // 1. Verify Soundcore packet framing & 8-bit sum checksum
        byte[] ancPacket = SoundcoreProtocol.BuildAmbientSoundCommand(
            AmbientSoundMode.NoiseCancellation,
            AncSubMode.Adaptive,
            4,
            TransparencySubMode.FullyTransparent);

        if (ancPacket.Length != 14 || ancPacket[0] != 0x08 || ancPacket[1] != 0xEE || ancPacket[5] != 0x06 || ancPacket[6] != 0x81)
        {
            Console.Error.WriteLine("FAIL: ANC packet header/command mismatch");
            return 2;
        }
        if (ancPacket[^1] != SoundcoreProtocol.ComputeChecksum(ancPacket.AsSpan(0, ancPacket.Length - 1)))
        {
            Console.Error.WriteLine("FAIL: ANC packet checksum mismatch");
            return 3;
        }

        byte[] manualMin = SoundcoreProtocol.BuildAmbientSoundCommand(
            AmbientSoundMode.NoiseCancellation,
            AncSubMode.Manual,
            1,
            TransparencySubMode.FullyTransparent);
        byte[] manualMax = SoundcoreProtocol.BuildAmbientSoundCommand(
            AmbientSoundMode.NoiseCancellation,
            AncSubMode.Manual,
            5,
            TransparencySubMode.FullyTransparent);
        if (manualMin[10] != 0x05 || manualMin[12] != 0x05 || manualMax[10] != 0x01 || manualMax[12] != 0x01)
        {
            Console.Error.WriteLine("FAIL: Manual ANC inverted level encoding mismatch");
            return 3;
        }

        // 2. Verify EQ packet encoding (0.0 dB => 120) and captured Space One format.
        byte[] eqPacket = SoundcoreProtocol.BuildEqualizerCommand(0x0000, new double[8], bassUp: false);
        if (eqPacket.Length != 20 || eqPacket[5] != 0x02 || eqPacket[6] != 0x81 || eqPacket[11] != 120)
        {
            Console.Error.WriteLine("FAIL: EQ packet encoding mismatch");
            return 4;
        }
        byte[] eqSpaceOne = SoundcoreProtocol.BuildSpaceOneEqualizerCommand(0x0015, new double[8], bassUp: false, isCustom: false);
        byte[] eqDrc = SoundcoreProtocol.BuildEqualizerWithDrcCommand(0xFEFE, new double[8], bassUp: false, bandSlotCount: 9);
        byte[] customSpaceOne = SoundcoreProtocol.BuildSpaceOneEqualizerCommand(0xFEFE, new double[8], bassUp: false, isCustom: true);
        if (eqSpaceOne.Length != 63 || eqSpaceOne[5] != 0x03 || eqSpaceOne[6] != 0x87 || eqSpaceOne[7] != 0x3F ||
            eqSpaceOne[9] != 0x15 || eqSpaceOne[10] != 0x00 || eqSpaceOne[13] != 120 || eqSpaceOne[51] != 120 ||
            customSpaceOne[9] != 0x7E || customSpaceOne[10] != 0x7E ||
            eqDrc.Length != 30 || eqDrc[6] != 0x83 || eqDrc[28] != 0x78)
        {
            Console.Error.WriteLine("FAIL: captured Space One mobile EQ packet mismatch");
            return 4;
        }

        // 3. Verify inbound packet parsing + Custom Transparency level encoding
        byte[] transPacket = SoundcoreProtocol.BuildAmbientSoundCommand(
            AmbientSoundMode.Transparency,
            AncSubMode.Adaptive,
            1,
            TransparencySubMode.VocalMode,
            transparencyLevel: 4);
        if (transPacket.Length != 14 || transPacket[9] != 0x01 || transPacket[11] != 0x01 || transPacket[12] != 0x04)
        {
            Console.Error.WriteLine("FAIL: Transparency level packet mismatch");
            return 5;
        }

        byte[] ack10 = [0x09, 0xFF, 0x00, 0x00, 0x01, 0x06, 0x81, 0x0A, 0x00, 0x9A];
        if (!SoundcoreProtocol.TryParseInboundPacket(ack10, out _, out var ackDesc) ||
            !ackDesc.Contains("Acknowledged", StringComparison.Ordinal))
        {
            Console.Error.WriteLine("FAIL: 10-byte 06 81 ACK parser mismatch");
            return 5;
        }

        byte[] inboundBody = [0x09, 0xFF, 0x00, 0x00, 0x01, 0x06, 0x81, 0x0E, 0x00, 0x01, 0x00, 0x01, 0x04];
        byte[] inbound = [.. inboundBody, SoundcoreProtocol.ComputeChecksum(inboundBody)];
        if (!SoundcoreProtocol.TryParseInboundPacket(inbound, out var snap, out _) ||
            snap?.AmbientMode != AmbientSoundMode.Transparency ||
            snap?.TransparencySubMode != TransparencySubMode.VocalMode)
        {
            Console.Error.WriteLine("FAIL: Inbound packet parser mismatch");
            return 5;
        }

        // 4. Verify all built-in EQ presets & Space One profile
        if (EqPresetCatalog.BuiltInPresets.Count < 20 || EqPresetCatalog.BuiltInPresets.Any(p => p.BandsDb.Length != 8))
        {
            Console.Error.WriteLine("FAIL: Invalid EQ preset catalog");
            return 6;
        }
        if (!SoundcoreDeviceProfile.Catalog.Any(p => p.ModelId == "A3035" && p.DisplayName == "Space One"))
        {
            Console.Error.WriteLine("FAIL: Space One (A3035) missing from catalog");
            return 7;
        }

        if (!WindowsBluetoothService.SelfTestMarshalSelect())
        {
            Console.Error.WriteLine("FAIL: FD_SET struct marshaling failed");
            return 8;
        }

        // 5. Verify MainWindow XAML + MainViewModel instantiation
        using var vm = new MainViewModel();
        var win = new MainWindow();
        win.ForceClose();

        Console.WriteLine($"PASS: Protocol framing, EQ presets ({EqPresetCatalog.BuiltInPresets.Count}), and WPF MainWindow verified.");
        return 0;
    }
}
