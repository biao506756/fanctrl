using System.Reflection;
using LibreHardwareMonitor.Hardware;

namespace FanTuner.HAL.Tach;

/// <summary>
/// Reads fan tachometer values from LHM Super I/O internal state (Nct677X.Fans[]).
/// LHM updates these on hardware.Update() even when Fan sensors are not exposed in the public API.
/// </summary>
public static class LhmSuperIoFanTachReader
{
    private static readonly FieldInfo? SuperIoField = ResolveSuperIoField();
    private static readonly PropertyInfo? FansProperty = ResolveFansProperty();

    public static bool IsAvailable => SuperIoField is not null && FansProperty is not null;

    public static float?[]? TryReadFans(IHardware hardware)
    {
        if (SuperIoField is null || FansProperty is null)
            return null;

        var superIo = SuperIoField.GetValue(hardware);
        if (superIo is null)
            return null;

        return FansProperty.GetValue(superIo) as float?[];
    }

    public static IReadOnlyList<SuperIoFanTachSnapshot> Scan(Computer computer)
    {
        var results = new List<SuperIoFanTachSnapshot>();

        foreach (var hardware in computer.Hardware)
            ScanRecursive(hardware, results);

        return results;
    }

    private static void ScanRecursive(IHardware hardware, List<SuperIoFanTachSnapshot> results)
    {
        hardware.Update();

        if (IsSuperIoHardware(hardware))
        {
            var fans = TryReadFans(hardware);
            if (fans is { Length: > 0 })
            {
                results.Add(new SuperIoFanTachSnapshot(
                    hardware.Identifier.ToString(),
                    hardware.Name,
                    fans));
            }
        }

        foreach (var sub in hardware.SubHardware)
            ScanRecursive(sub, results);
    }

    public static bool IsSuperIoHardware(IHardware hardware)
    {
        var typeName = hardware.GetType().Name;
        return typeName.Contains("SuperIO", StringComparison.OrdinalIgnoreCase)
               || hardware.Name.Contains("Nuvoton", StringComparison.OrdinalIgnoreCase)
               || hardware.Name.Contains("NCT", StringComparison.OrdinalIgnoreCase)
               || hardware.Name.Contains("ITE", StringComparison.OrdinalIgnoreCase);
    }

    private static FieldInfo? ResolveSuperIoField()
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (!assembly.FullName?.StartsWith("LibreHardwareMonitorLib", StringComparison.Ordinal) ?? true)
                continue;

            var type = assembly.GetType("LibreHardwareMonitor.Hardware.Motherboard.SuperIOHardware");
            var field = type?.GetField("_superIO", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field is not null)
                return field;
        }

        return null;
    }

    private static PropertyInfo? ResolveFansProperty()
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (!assembly.FullName?.StartsWith("LibreHardwareMonitorLib", StringComparison.Ordinal) ?? true)
                continue;

            var type = assembly.GetType("LibreHardwareMonitor.Hardware.Motherboard.Lpc.ISuperIO")
                       ?? assembly.GetTypes().FirstOrDefault(t => t.Name == "ISuperIO" && t.IsInterface);

            var property = type?.GetProperty("Fans");
            if (property is not null)
                return property;
        }

        return null;
    }
}

public sealed record SuperIoFanTachSnapshot(
    string HardwareIdentifier,
    string HardwareName,
    float?[] Fans);
