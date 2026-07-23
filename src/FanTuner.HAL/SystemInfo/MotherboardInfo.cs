namespace FanTuner.HAL.SystemInfo;

/// <summary>CPU-Z level motherboard information.</summary>
public sealed record MotherboardInfo
{
    public string Manufacturer { get; init; } = string.Empty;
    public string Product { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;
    public string SerialNumber { get; init; } = string.Empty;

    // BIOS info (from Win32_BIOS)
    public string BiosVendor { get; init; } = string.Empty;
    public string BiosVersion { get; init; } = string.Empty;
    public string BiosDate { get; init; } = string.Empty;       // e.g. "20240315"
    public bool IsUefi { get; init; }

    public string BiosDisplay =>
        $"{BiosVendor} {BiosVersion} ({BiosDate}) {(IsUefi ? "UEFI" : "Legacy")}";

    public string BoardDisplay =>
        string.IsNullOrWhiteSpace(Product)
            ? "Unknown"
            : $"{Manufacturer} {Product}" + (string.IsNullOrWhiteSpace(Version) ? "" : $" v{Version}");
}
