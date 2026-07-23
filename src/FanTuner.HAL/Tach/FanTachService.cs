using FanTuner.HAL.Profiles;
using LibreHardwareMonitor.Hardware;

namespace FanTuner.HAL.Tach;

public interface IFanTachService
{
    void Refresh();
    float? GetMotherboardRpm(string hardwareIdentifier, int tachIndex);
    IReadOnlyList<GpuFanTachSnapshot> GpuFans { get; }
    IReadOnlyList<SuperIoFanTachSnapshot> MotherboardSnapshots { get; }
    MotherboardFanProfile ActiveProfile { get; }
    BoardProfile? ResolvedBoardProfile { get; }
    string? MotherboardName { get; }
}

public sealed class FanTachService : IFanTachService
{
    private readonly Computer _computer;
    private readonly Dictionary<string, float?[]> _motherboardFans = new(StringComparer.OrdinalIgnoreCase);

    public FanTachService(Computer computer)
    {
        _computer = computer;
        MotherboardName = DetectMotherboardName();
        ActiveProfile = MotherboardFanProfiles.Resolve(MotherboardName);
        ResolvedBoardProfile = BoardProfileLoader.TryGet(MotherboardName);
    }

    /// <summary>
    /// Data-driven board profile resolved from JSON when a verified entry matches the detected board.
    /// Null when no profile matches — in that case the legacy <see cref="ActiveProfile"/> (LHM auto-detected)
    /// remains the source of truth for channel mapping. Consumed by <c>LhmFanControllerBase</c> to drive
    /// channel identification and tach mapping (BoardProfile first, legacy fallback).
    /// </summary>
    public BoardProfile? ResolvedBoardProfile { get; }

    public MotherboardFanProfile ActiveProfile { get; }

    public string? MotherboardName { get; }

    public IReadOnlyList<GpuFanTachSnapshot> GpuFans { get; private set; } = [];

    public IReadOnlyList<SuperIoFanTachSnapshot> MotherboardSnapshots { get; private set; } = [];

    public void Refresh()
    {
        _motherboardFans.Clear();

        foreach (var hardware in _computer.Hardware)
            RefreshRecursive(hardware);

        GpuFans = LhmGpuFanTachReader.Scan(_computer);
        MotherboardSnapshots = LhmSuperIoFanTachReader.Scan(_computer);
    }

    public float? GetMotherboardRpm(string hardwareIdentifier, int tachIndex)
    {
        if (!_motherboardFans.TryGetValue(hardwareIdentifier, out var fans))
            return null;

        if (tachIndex < 0 || tachIndex >= fans.Length)
            return null;

        return fans[tachIndex];
    }

    private void RefreshRecursive(IHardware hardware)
    {
        hardware.Update();

        if (LhmSuperIoFanTachReader.IsSuperIoHardware(hardware))
        {
            var fans = LhmSuperIoFanTachReader.TryReadFans(hardware);
            if (fans is { Length: > 0 })
                _motherboardFans[hardware.Identifier.ToString()] = fans;
        }

        foreach (var sensor in hardware.Sensors.Where(s => s.SensorType == SensorType.Fan))
        {
            if (sensor.Value is null)
                continue;

            var key = hardware.Identifier.ToString();
            if (!_motherboardFans.TryGetValue(key, out var existing))
            {
                existing = new float?[Math.Max(sensor.Index + 1, 7)];
                _motherboardFans[key] = existing;
            }

            if (sensor.Index >= 0 && sensor.Index < existing.Length)
                existing[sensor.Index] = sensor.Value;
        }

        foreach (var sub in hardware.SubHardware)
            RefreshRecursive(sub);
    }

    private string? DetectMotherboardName()
    {
        foreach (var hardware in _computer.Hardware)
        {
            if (hardware.HardwareType is HardwareType.Motherboard)
                return hardware.Name;
        }

        return null;
    }
}
