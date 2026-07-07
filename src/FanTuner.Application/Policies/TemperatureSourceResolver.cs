using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL;

namespace FanTuner.Application.Policies;

public readonly record struct TemperatureResolution(float Value, bool IsValid, string SourceLabel);

public sealed class TemperatureSourceResolver
{
    public TemperatureResolution Resolve(TemperatureSourceMode mode, TelemetrySnapshot snapshot)
    {
        return mode switch
        {
            TemperatureSourceMode.CpuCcdAverage => FromCpuSnapshot(snapshot),
            TemperatureSourceMode.CpuPackage => FromSensor(snapshot, FindCpuPackage),
            TemperatureSourceMode.GpuCore => FromSensor(snapshot, FindGpuCore),
            TemperatureSourceMode.GpuHotspot => FromSensor(snapshot, FindGpuHotspot),
            TemperatureSourceMode.Chipset => FromSensor(snapshot, FindChipset),
            TemperatureSourceMode.Motherboard => FromSensor(snapshot, FindMotherboard),
            TemperatureSourceMode.Vrm => FromSensor(snapshot, FindVrm),
            TemperatureSourceMode.MaxCpuGpu => ResolveMax(
                FromCpuSnapshot(snapshot),
                FromSensor(snapshot, FindGpuCore)),
            TemperatureSourceMode.MaxAll => ResolveMaxAll(snapshot),
            TemperatureSourceMode.Fixed => new TemperatureResolution(50f, true, "固定"),
            TemperatureSourceMode.CustomSensor => FromCpuSnapshot(snapshot),
            _ => FromCpuSnapshot(snapshot)
        };
    }

    private static TemperatureResolution FromCpuSnapshot(TelemetrySnapshot snapshot)
    {
        var cpu = snapshot.CpuTemperature;
        return new TemperatureResolution(cpu.Value, cpu.Value is > 0 and < 110, cpu.SourceLabel);
    }

    private static TemperatureResolution FromSensor(
        TelemetrySnapshot snapshot,
        Func<IReadOnlyList<SensorReading>, float?> finder)
    {
        var value = finder(snapshot.Sensors);
        return value is > 0 and < 110
            ? new TemperatureResolution(value.Value, true, "传感器")
            : FromCpuSnapshot(snapshot);
    }

    private static TemperatureResolution ResolveMax(TemperatureResolution a, TemperatureResolution b)
    {
        if (!a.IsValid && !b.IsValid)
            return a;
        if (!a.IsValid)
            return b;
        if (!b.IsValid)
            return a;

        return a.Value >= b.Value ? a : b;
    }

    private static TemperatureResolution ResolveMaxAll(TelemetrySnapshot snapshot)
    {
        var temps = snapshot.Sensors
            .Where(s => s is { Type: SensorType.Temperature, IsValid: true, Value: > 0 and < 110 })
            .Select(s => s.Value)
            .ToList();

        if (temps.Count == 0)
            return FromCpuSnapshot(snapshot);

        return new TemperatureResolution(temps.Max(), true, "最高温");
    }

    private static float? FindCpuPackage(IReadOnlyList<SensorReading> sensors)
        => sensors.FirstOrDefault(s =>
            s.Type == SensorType.Temperature
            && (s.Name.Contains("Tctl", StringComparison.OrdinalIgnoreCase)
                || s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase)))?.Value;

    private static float? FindGpuCore(IReadOnlyList<SensorReading> sensors)
        => sensors.FirstOrDefault(s =>
            s.Type == SensorType.Temperature
            && (s.Name.Contains("GPU Core", StringComparison.OrdinalIgnoreCase)
                || s.Name.Equals("GPU", StringComparison.OrdinalIgnoreCase)))?.Value;

    private static float? FindGpuHotspot(IReadOnlyList<SensorReading> sensors)
        => sensors.FirstOrDefault(s =>
            s.Type == SensorType.Temperature
            && s.Name.Contains("Hot Spot", StringComparison.OrdinalIgnoreCase))?.Value;

    private static float? FindChipset(IReadOnlyList<SensorReading> sensors)
        => sensors.FirstOrDefault(s =>
            s.Type == SensorType.Temperature
            && (s.Name.Contains("Chipset", StringComparison.OrdinalIgnoreCase)
                || s.Name.Contains("Southbridge", StringComparison.OrdinalIgnoreCase)
                || s.Name.Contains("PCH", StringComparison.OrdinalIgnoreCase)
                || s.Name.Contains("南桥", StringComparison.OrdinalIgnoreCase)))?.Value;

    private static float? FindMotherboard(IReadOnlyList<SensorReading> sensors)
        => sensors.FirstOrDefault(s =>
            s.Type == SensorType.Temperature
            && s.HardwareName.Contains("Motherboard", StringComparison.OrdinalIgnoreCase))?.Value;

    private static float? FindVrm(IReadOnlyList<SensorReading> sensors)
        => sensors.FirstOrDefault(s =>
            s.Type == SensorType.Temperature
            && s.Name.Contains("VRM", StringComparison.OrdinalIgnoreCase))?.Value;
}
