using LibreHardwareMonitor.Hardware;

namespace FanTuner.HAL.Tach;

internal static class LhmGpuFanTachReader
{
    public static IReadOnlyList<GpuFanTachSnapshot> Scan(Computer computer)
    {
        var results = new List<GpuFanTachSnapshot>();

        foreach (var hardware in computer.Hardware)
            ScanRecursive(hardware, results);

        return results;
    }

    private static void ScanRecursive(IHardware hardware, List<GpuFanTachSnapshot> results)
    {
        hardware.Update();

        if (hardware.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
        {
            foreach (var sensor in hardware.Sensors.Where(s => s.SensorType == SensorType.Fan))
            {
                results.Add(new GpuFanTachSnapshot(
                    hardware.Identifier.ToString(),
                    hardware.Name,
                    sensor.Identifier.ToString(),
                    sensor.Name,
                    sensor.Value));
            }
        }

        foreach (var sub in hardware.SubHardware)
            ScanRecursive(sub, results);
    }
}

public sealed record GpuFanTachSnapshot(
    string HardwareIdentifier,
    string HardwareName,
    string SensorIdentifier,
    string SensorName,
    float? Rpm);
