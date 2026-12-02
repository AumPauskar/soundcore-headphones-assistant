namespace SoundcoreControl.Models;

public sealed class EqPreset
{
    public required string Id { get; init; }
    public required string Name { get; set; }
    public required string Category { get; init; }
    public required double[] BandsDb { get; set; } // 8 bands: 100, 200, 400, 800, 1.6k, 3.2k, 6.4k, 12.8k
    public bool IsCustom { get; init; }
    public ushort ProtocolPresetId { get; init; }

    public EqPreset Clone() => new()
    {
        Id = Id,
        Name = Name,
        Category = Category,
        BandsDb = (double[])BandsDb.Clone(),
        IsCustom = IsCustom,
        ProtocolPresetId = ProtocolPresetId
    };
}

public static class EqPresetCatalog
{
    public static readonly string[] BandLabels =
    [
        "100Hz", "200Hz", "400Hz", "800Hz", "1.6kHz", "3.2kHz", "6.4kHz", "12.8kHz"
    ];

    public static IReadOnlyList<EqPreset> BuiltInPresets { get; } =
    [
        new() { Id = "signature", Name = "Soundcore Signature", Category = "Default", ProtocolPresetId = 0x0000, BandsDb = [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0] },
        new() { Id = "acoustic", Name = "Acoustic", Category = "Balanced", ProtocolPresetId = 0x0001, BandsDb = [2.0, 1.0, 2.0, 1.5, 2.5, 2.5, 2.0, 1.5] },
        new() { Id = "bass_booster", Name = "Bass Booster", Category = "Bass", ProtocolPresetId = 0x0002, BandsDb = [5.0, 4.0, 2.5, 1.0, 0.0, 0.0, 0.0, 0.0] },
        new() { Id = "bass_reducer", Name = "Bass Reducer", Category = "Clarity", ProtocolPresetId = 0x0003, BandsDb = [-5.0, -4.0, -2.5, -1.0, 0.0, 0.0, 0.0, 0.0] },
        new() { Id = "classical", Name = "Classical", Category = "Genre", ProtocolPresetId = 0x0004, BandsDb = [2.5, 2.0, 0.0, 0.0, 0.0, 1.0, 2.5, 3.0] },
        new() { Id = "podcast", Name = "Podcast", Category = "Voice", ProtocolPresetId = 0x0005, BandsDb = [-3.0, -1.5, 1.0, 3.5, 4.0, 3.0, 1.0, -1.5] },
        new() { Id = "dance", Name = "Dance", Category = "Electronic", ProtocolPresetId = 0x0006, BandsDb = [3.5, 2.0, 0.0, -1.0, 0.5, 2.5, 3.5, 2.5] },
        new() { Id = "deep", Name = "Deep", Category = "Bass", ProtocolPresetId = 0x0007, BandsDb = [4.0, 3.0, 1.5, 0.5, -0.5, -1.0, -1.5, -2.0] },
        new() { Id = "electronic", Name = "Electronic", Category = "Electronic", ProtocolPresetId = 0x0008, BandsDb = [4.0, 3.0, -0.5, -1.5, 0.5, 2.5, 3.5, 4.0] },
        new() { Id = "flat", Name = "Flat", Category = "Studio", ProtocolPresetId = 0x0009, BandsDb = [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0] },
        new() { Id = "hip_hop", Name = "Hip-Hop", Category = "Bass", ProtocolPresetId = 0x000A, BandsDb = [4.5, 3.5, 1.5, 0.5, -1.0, 0.5, 2.0, 2.5] },
        new() { Id = "jazz", Name = "Jazz", Category = "Genre", ProtocolPresetId = 0x000B, BandsDb = [2.0, 1.5, -1.0, 1.5, 2.0, 1.5, 2.0, 2.5] },
        new() { Id = "latin", Name = "Latin", Category = "Genre", ProtocolPresetId = 0x000C, BandsDb = [3.0, 2.0, 0.0, 0.0, -1.0, 1.5, 2.5, 3.5] },
        new() { Id = "lounge", Name = "Lounge", Category = "Chill", ProtocolPresetId = 0x000D, BandsDb = [-2.0, -1.0, 1.0, 2.5, 2.0, 1.0, -1.0, -1.5] },
        new() { Id = "piano", Name = "Piano", Category = "Instrumental", ProtocolPresetId = 0x000E, BandsDb = [1.5, 1.0, 0.0, 2.0, 2.5, 2.0, 2.5, 1.5] },
        new() { Id = "pop", Name = "Pop", Category = "Genre", ProtocolPresetId = 0x000F, BandsDb = [-1.0, 1.0, 2.5, 3.0, 2.0, 0.5, -1.0, -1.5] },
        new() { Id = "rnb", Name = "R&B", Category = "Genre", ProtocolPresetId = 0x0010, BandsDb = [3.5, 4.5, 2.0, -1.5, 0.5, 2.0, 2.5, 3.0] },
        new() { Id = "rock", Name = "Rock", Category = "Genre", ProtocolPresetId = 0x0011, BandsDb = [3.5, 2.5, -1.0, -1.5, 0.5, 2.5, 3.5, 4.0] },
        new() { Id = "small_speakers", Name = "Small Speakers", Category = "Clarity", ProtocolPresetId = 0x0012, BandsDb = [4.0, 3.0, 1.5, 0.0, -1.0, -2.0, -2.5, -3.0] },
        new() { Id = "spoken_word", Name = "Spoken Word", Category = "Voice", ProtocolPresetId = 0x0013, BandsDb = [-3.5, -2.0, 0.5, 3.5, 4.5, 3.5, 0.5, -2.5] },
        new() { Id = "treble_booster", Name = "Treble Booster", Category = "Treble", ProtocolPresetId = 0x0014, BandsDb = [0.0, 0.0, 0.0, 0.5, 1.5, 3.0, 4.5, 5.0] },
        new() { Id = "treble_reducer", Name = "Treble Reducer", Category = "Clarity", ProtocolPresetId = 0x0015, BandsDb = [0.0, 0.0, 0.0, -0.5, -1.5, -3.0, -4.5, -5.0] },
        new() { Id = "hearid_custom", Name = "HearID Signature", Category = "Personalized", ProtocolPresetId = 0xFEFE, BandsDb = [2.5, 1.5, -0.5, 0.5, 2.0, 3.0, 2.5, 3.5] }
    ];
}
