namespace FanTuner.HAL.SystemInfo;

/// <summary>CPU-Z level GPU / graphics adapter information.</summary>
public sealed record GpuInfo
{
    public string Name { get; init; } = string.Empty;
    public string AdapterCompatibility { get; init; } = string.Empty;  // NVIDIA / AMD / Intel
    public string DriverVersion { get; init; } = string.Empty;
    public string DriverDate { get; init; } = string.Empty;

    // VRAM
    public long AdapterRamBytes { get; init; }
    public long AdapterRamMB => AdapterRamBytes / (1024 * 1024);
    public long AdapterRamGB => AdapterRamBytes / (1024 * 1024 * 1024);

    // Performance
    public int CurrentRefreshRateHz { get; init; }
    public uint CurrentHorizontalRes { get; init; }
    public uint CurrentVerticalRes { get; init; }
    public ushort CurrentBitsPerPixel { get; init; }

    // Extra
    public string VideoProcessor { get; init; } = string.Empty;
    public string VideoArchitecture { get; init; } = string.Empty;
    public string VideoModeDescription { get; init; } = string.Empty;
    public string PnpDeviceId { get; init; } = string.Empty;

    public string VramDisplay => AdapterRamGB >= 1
        ? $"{AdapterRamGB} GB"
        : $"{AdapterRamMB} MB";

    public string ResolutionDisplay => CurrentHorizontalRes > 0
        ? $"{CurrentHorizontalRes}x{CurrentVerticalRes} @ {CurrentRefreshRateHz}Hz"
        : "—";

    public string DriverDisplay =>
        string.IsNullOrWhiteSpace(DriverVersion) ? "—"
            : $"{DriverVersion}" + (string.IsNullOrWhiteSpace(DriverDate) ? "" : $" ({DriverDate})");
}
