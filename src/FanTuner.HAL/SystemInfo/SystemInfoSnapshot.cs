namespace FanTuner.HAL.SystemInfo;

/// <summary>Aggregated system information snapshot (CPU-Z level).</summary>
public sealed class SystemInfoSnapshot
{
    public CpuInfo Cpu { get; init; } = new();
    public MotherboardInfo Motherboard { get; init; } = new();
    public MemoryInfo Memory { get; init; } = new();
    public IReadOnlyList<GpuInfo> Gpus { get; init; } = [];
    public string OsName { get; init; } = string.Empty;
    public string MachineName { get; init; } = string.Empty;
    public DateTime Timestamp { get; init; }
}
