namespace FanTuner.HAL.SystemInfo;

/// <summary>CPU-Z level CPU information snapshot.</summary>
public sealed record CpuInfo
{
    public string Name { get; init; } = string.Empty;
    public string Manufacturer { get; init; } = string.Empty;
    public int MaxClockSpeedMHz { get; init; }
    public int CurrentClockSpeedMHz { get; init; }
    public int NumberOfCores { get; init; }
    public int NumberOfLogicalProcessors { get; init; }
    public string SocketDesignation { get; init; } = string.Empty;
    public ushort Architecture { get; init; }           // 9 = x64, 0 = x86, 5 = ARM32, 12 = ARM64
    public string ArchitectureDisplay => Architecture switch
    {
        9 => "x64 (64-bit)",
        0 => "x86 (32-bit)",
        5 => "ARM32",
        12 => "ARM64 (64-bit)",
        _ => $"Unknown ({Architecture})"
    };

    public ushort Family { get; init; }
    public ushort Level { get; init; }                  // type field in Win32_Processor
    public string ProcessorId { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Caption { get; init; } = string.Empty;

    // Cache info (populated via Win32_CacheMemory)
    public int L1DataCacheKB { get; init; }
    public int L1InstructionCacheKB { get; init; }
    public int L2CacheKB { get; init; }
    public int L3CacheKB { get; init; }

    // Extracted from Name/Caption
    public string Codename => ExtractCodename();
    public string Technology => ExtractTechnology();

    public string L1CacheDisplay =>
        L1DataCacheKB > 0
            ? $"L1 Data: {L1DataCacheKB} KB · L1 Inst: {L1InstructionCacheKB} KB"
            : "—";

    public string L2CacheDisplay => L2CacheKB > 0 ? $"{L2CacheKB / 1024.0:F1} MB ({L2CacheKB} KB)" : "—";
    public string L3CacheDisplay => L3CacheKB > 0 ? $"{L3CacheKB / 1024.0:F1} MB ({L3CacheKB} KB)" : "—";

    public string ClockDisplay => CurrentClockSpeedMHz > 0
        ? $"{CurrentClockSpeedMHz} MHz ({CurrentClockSpeedMHz / 1000.0:F2} GHz)"
        : MaxClockSpeedMHz > 0 ? $"{MaxClockSpeedMHz} MHz" : "—";

    public string CoreDisplay =>
        $"{NumberOfCores} Cores · {NumberOfLogicalProcessors} Threads";

    private string ExtractCodename()
    {
        var text = $"{Name} {Caption} {Description}";
        // Common Zen codenames
        if (text.Contains("Summit", StringComparison.OrdinalIgnoreCase)) return "Zen (Summit Ridge)";
        if (text.Contains("Pinnacle", StringComparison.OrdinalIgnoreCase)) return "Zen+ (Pinnacle Ridge)";
        if (text.Contains("Matisse", StringComparison.OrdinalIgnoreCase)) return "Zen 2 (Matisse)";
        if (text.Contains("Vermeer", StringComparison.OrdinalIgnoreCase)) return "Zen 3 (Vermeer)";
        if (text.Contains("Raphael", StringComparison.OrdinalIgnoreCase)) return "Zen 4 (Raphael)";
        if (text.Contains("Granite", StringComparison.OrdinalIgnoreCase)) return "Zen 5 (Granite Ridge)";
        // Common Intel codenames
        if (text.Contains("Alder", StringComparison.OrdinalIgnoreCase)) return "Alder Lake";
        if (text.Contains("Raptor", StringComparison.OrdinalIgnoreCase)) return "Raptor Lake";
        if (text.Contains("Comet", StringComparison.OrdinalIgnoreCase)) return "Comet Lake";
        if (text.Contains("Rocket", StringComparison.OrdinalIgnoreCase)) return "Rocket Lake";
        if (text.Contains("Tiger", StringComparison.OrdinalIgnoreCase)) return "Tiger Lake";
        if (text.Contains("Meteor", StringComparison.OrdinalIgnoreCase)) return "Meteor Lake";
        if (text.Contains("Arrow", StringComparison.OrdinalIgnoreCase)) return "Arrow Lake";
        if (text.Contains("Coffee", StringComparison.OrdinalIgnoreCase)) return "Coffee Lake";
        if (text.Contains("Sky", StringComparison.OrdinalIgnoreCase) || text.Contains("Kaby", StringComparison.OrdinalIgnoreCase))
            return text.Contains("Kaby", StringComparison.OrdinalIgnoreCase) ? "Kaby Lake" : "Skylake";
        // ARM
        if (text.Contains("Snapdragon", StringComparison.OrdinalIgnoreCase)) return "Snapdragon X Elite";
        return text.Contains("Core", StringComparison.OrdinalIgnoreCase) ? "Intel Core" : "Unknown";
    }

    private string ExtractTechnology()
    {
        var text = $"{Name} {Caption}";
        // AMD: model numbers give clues: Ryzen 7xxx = 5nm (TSMC N5), 9xxx = 4nm (TSMC N4)
        if (text.Contains("Ryzen 9 99") || text.Contains("Ryzen 7 98") || text.Contains("Ryzen 5 96"))
            return "4 nm (TSMC N4P)";
        if (text.Contains("Ryzen 9 79") || text.Contains("Ryzen 7 78") || text.Contains("Ryzen 5 76"))
            return "5 nm (TSMC N5)";
        if (text.Contains("Ryzen 9 59") || text.Contains("Ryzen 7 58") || text.Contains("Ryzen 5 56"))
            return "7 nm (TSMC N7)";
        // Intel: Core Ultra 2xx = Intel 4 (7nm), 14th/13th = Intel 7 (10nm Enhanced)
        if (text.Contains("Ultra 9 28") || text.Contains("Ultra 7 26") || text.Contains("Ultra 5 24"))
            return "TSMC N3B (3 nm)";
        if (text.Contains("Ultra 9 18") || text.Contains("Ultra 7 16") || text.Contains("Ultra 5 12"))
            return "Intel 4 (7 nm)";
        if (text.Contains("Core i9-14") || text.Contains("Core i7-14") || text.Contains("Core i5-14") ||
            text.Contains("Core i9-13") || text.Contains("Core i7-13") || text.Contains("Core i5-13"))
            return "Intel 7 (10 nm Enhanced)";
        if (text.Contains("Core i9-12") || text.Contains("Core i7-12") || text.Contains("Core i5-12"))
            return "Intel 7 (10 nm)";
        if (text.Contains("Snapdragon", StringComparison.OrdinalIgnoreCase))
            return "4 nm (TSMC N4)";
        return "Unknown";
    }
}
