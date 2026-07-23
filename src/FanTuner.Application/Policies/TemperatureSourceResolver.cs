using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL;

namespace FanTuner.Application.Policies;

public readonly record struct TemperatureResolution(float Value, bool IsValid, string SourceLabel);

public sealed class TemperatureSourceResolver
{
    public TemperatureResolution Resolve(
        TemperatureSourceMode mode,
        TelemetrySnapshot snapshot,
        string? customSensorId = null)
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
            TemperatureSourceMode.MaxAll => ResolveAggregate(snapshot, AggregateKind.Max, "最高温"),
            TemperatureSourceMode.MinAll => ResolveAggregate(snapshot, AggregateKind.Min, "最低温"),
            TemperatureSourceMode.AverageAll => ResolveAggregate(snapshot, AggregateKind.Average, "平均温"),
            TemperatureSourceMode.Fixed => new TemperatureResolution(50f, true, "固定"),
            TemperatureSourceMode.CustomSensor => ResolveCustom(snapshot, customSensorId),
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

    private static TemperatureResolution ResolveCustom(TelemetrySnapshot snapshot, string? customSensorId)
    {
        if (string.IsNullOrWhiteSpace(customSensorId))
            return FromCpuSnapshot(snapshot);

        var match = snapshot.Sensors.FirstOrDefault(s =>
            s.Type == SensorType.Temperature
            && (s.Identifier.Equals(customSensorId, StringComparison.OrdinalIgnoreCase)
                || s.Name.Equals(customSensorId, StringComparison.OrdinalIgnoreCase)));

        return match is { IsValid: true, Value: > 0 and < 110 }
            ? new TemperatureResolution(match.Value, true, match.Name)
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

    private enum AggregateKind { Max, Min, Average }

    private static TemperatureResolution ResolveAggregate(
        TelemetrySnapshot snapshot,
        AggregateKind kind,
        string label)
    {
        var temps = snapshot.Sensors
            .Where(s => s is { Type: SensorType.Temperature, IsValid: true, Value: > 0 and < 110 })
            .Select(s => s.Value)
            .ToList();

        if (temps.Count == 0)
            return FromCpuSnapshot(snapshot);

        var value = kind switch
        {
            AggregateKind.Max => temps.Max(),
            AggregateKind.Min => temps.Min(),
            AggregateKind.Average => temps.Average(),
            _ => temps.Max()
        };

        return new TemperatureResolution(value, true, label);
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
