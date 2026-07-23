namespace FanTuner.HAL.SystemInfo;

/// <summary>CPU-Z level memory (RAM) information.</summary>
public sealed record MemoryInfo
{
    public IReadOnlyList<MemoryModule> Modules { get; init; } = [];

    public long TotalPhysicalBytes { get; init; }
    public long TotalPhysicalMB => TotalPhysicalBytes / (1024 * 1024);
    public long TotalPhysicalGB => TotalPhysicalBytes / (1024 * 1024 * 1024);

    public string TotalDisplay => TotalPhysicalGB >= 1
        ? $"{TotalPhysicalGB} GB"
        : $"{TotalPhysicalMB} MB";

    public string ChannelDisplay => Modules.Count switch
    {
        0 => "Unknown",
        1 => "Single Channel",
        2 => "Dual Channel",
        4 => "Quad Channel",
        _ => $"{Modules.Count} Slots Populated"
    };

    public string MemoryTypeDisplay
    {
        get
        {
            if (Modules.Count == 0) return "Unknown";
            return Modules[0].MemoryType switch
            {
                20 => "DDR",
                21 => "DDR2",
                22 => "DDR2 FB-DIMM",
                24 => "DDR3",
                26 => "DDR4",
                34 => "DDR5",
                _ => "Unknown"
            };
        }
    }
}

/// <summary>Single memory module (DIMM) information.</summary>
public sealed record MemoryModule
{
    public string Manufacturer { get; init; } = string.Empty;
    public string PartNumber { get; init; } = string.Empty;
    public string SerialNumber { get; init; } = string.Empty;
    public string DeviceLocator { get; init; } = string.Empty;   // e.g. "DIMM_A2"
    public long CapacityBytes { get; init; }
    public int SpeedMHz { get; init; }
    public int ConfiguredSpeedMHz { get; init; }
    public ushort MemoryType { get; init; }                       // 24=DDR3, 26=DDR4, 34=DDR5
    public string FormFactorDisplay => FormFactor switch
    {
        8 => "DIMM",
        12 => "SODIMM",
        _ => $"Type {FormFactor}"
    };
    public ushort FormFactor { get; init; }

    public string CapacityDisplay => CapacityBytes >= 1_073_741_824
        ? $"{CapacityBytes / 1_073_741_824} GB"
        : $"{CapacityBytes / 1_048_576} MB";

    public string SpeedDisplay =>
        SpeedMHz > 0
            ? $"{SpeedMHz} MHz" + (ConfiguredSpeedMHz > 0 && ConfiguredSpeedMHz != SpeedMHz
                ? $" (configured {ConfiguredSpeedMHz} MHz)"
                : "")
            : "—";

    public string DdrTypeDisplay => MemoryType switch
    {
        20 => "DDR",
        21 => "DDR2",
        22 => "DDR2 FB-DIMM",
        24 => "DDR3",
        26 => "DDR4",
        34 => "DDR5",
        _ => $"Unknown (0x{MemoryType:X})"
    };
}
