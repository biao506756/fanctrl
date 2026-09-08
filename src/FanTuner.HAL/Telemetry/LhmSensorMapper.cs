using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.HAL.Telemetry;

public static class LhmSensorMapper
{
    public static IReadOnlyList<TelemetryMetric> MapFromSensors(IReadOnlyList<SensorReading> sensors)
    {
        var metrics = new List<TelemetryMetric>(sensors.Count);

        foreach (var sensor in sensors)
        {
            if (!sensor.IsValid)
                continue;

            var type = MapMetricType(sensor.Type);
            if (type == TelemetryMetricType.Unknown)
                continue;

            // LHM Data is GiB; SmallData (including VRAM) is MiB.
            // Keep the original identity/name while publishing one capacity unit.
            var value = sensor.Type == SensorType.SmallData ? sensor.Value / 1024f : sensor.Value;
            if (!float.IsFinite(sensor.Value) || !IsValueInRange(type, value))
                continue;

            metrics.Add(new TelemetryMetric(
                sensor.Identifier,
                sensor.HardwareName,
                sensor.Name,
                type,
                ResolveGroup(sensor),
                ResolveUnit(type),
                value,
                true));
        }

        return metrics;
    }

    public static TelemetryMetricType MapMetricType(SensorType sensorType) => sensorType switch
    {
        SensorType.Temperature => TelemetryMetricType.Temperature,
        SensorType.Voltage => TelemetryMetricType.Voltage,
        SensorType.Fan => TelemetryMetricType.FanSpeed,
        SensorType.Load => TelemetryMetricType.Load,
        SensorType.Clock => TelemetryMetricType.Clock,
        SensorType.Power => TelemetryMetricType.Power,
        SensorType.Current => TelemetryMetricType.Current,
        SensorType.Control => TelemetryMetricType.FanDuty,
        SensorType.Data or SensorType.SmallData => TelemetryMetricType.Data,
        _ => TelemetryMetricType.Unknown
    };

    public static TelemetryMetricGroup ResolveGroup(SensorReading sensor)
    {
        var hardware = sensor.HardwareName;
        var name = sensor.Name;
        var identifier = sensor.Identifier;

        if (sensor.Type == SensorType.Fan || sensor.Type == SensorType.Control)
            return TelemetryMetricGroup.Fan;

        // Stable LHM hardware paths disambiguate Intel GPUs, CPU SoC power and
        // Super I/O sensors named CPU Core. Names remain a legacy fixture fallback.
        if (StartsWithAny(identifier, "/gpu-"))
            return TelemetryMetricGroup.Gpu;
        if (StartsWithAny(identifier, "/amdcpu/", "/intelcpu/", "/genericcpu/"))
            return TelemetryMetricGroup.Cpu;
        if (StartsWithAny(identifier, "/ram/", "/vram/"))
            return TelemetryMetricGroup.Memory;
        if (StartsWithAny(identifier, "/lpc/", "/motherboard/"))
            return TelemetryMetricGroup.Motherboard;

        if (ContainsAny(hardware, "NVIDIA", "GeForce", "Radeon", "AMD GPU")
            || ContainsAny(name, "GPU", "Graphics"))
            return TelemetryMetricGroup.Gpu;

        if (ContainsAny(hardware, "Memory", "RAM"))
            return TelemetryMetricGroup.Memory;

        if (ContainsAny(hardware, "Motherboard", "Mainboard", "ASRock", "ASUS", "MSI", "Gigabyte", "SuperIO", "ITE", "Nuvoton"))
            return TelemetryMetricGroup.Motherboard;

        if (ContainsAny(hardware, "CPU", "Ryzen", "Intel", "AMD")
            || ContainsAny(name, "CCD", "Core", "Package", "Tctl", "Tdie"))
            return TelemetryMetricGroup.Cpu;

        if (ContainsAny(hardware, "System", "Chipset")
            || ContainsAny(name, "VRM", "PCH", "Chipset", "Southbridge", "+12V", "+5V", "+3.3V"))
            return TelemetryMetricGroup.Motherboard;

        return TelemetryMetricGroup.Other;
    }

    public static string ResolveUnit(TelemetryMetricType type) => type switch
    {
        TelemetryMetricType.Temperature => "°C",
        TelemetryMetricType.Voltage => "V",
        TelemetryMetricType.Clock => "MHz",
        TelemetryMetricType.Load => "%",
        TelemetryMetricType.Power => "W",
        TelemetryMetricType.Current => "A",
        TelemetryMetricType.FanSpeed => "RPM",
        TelemetryMetricType.FanDuty => "%",
        TelemetryMetricType.Data => "GiB",
        _ => string.Empty
    };

    private static bool IsValueInRange(TelemetryMetricType type, float value) => type switch
    {
        TelemetryMetricType.Temperature => value is > 0 and < 150,
        TelemetryMetricType.Voltage => value is > 0 and < 100,
        TelemetryMetricType.Clock => value is > 0 and < 10000,
        TelemetryMetricType.Load => value is >= 0 and <= 100,
        TelemetryMetricType.Power => value is >= 0 and < 1000,
        TelemetryMetricType.Current => value is >= 0 and < 200,
        TelemetryMetricType.FanSpeed => value is >= 0 and < 20000,
        TelemetryMetricType.FanDuty => value is >= 0 and <= 100,
        TelemetryMetricType.Data => float.IsFinite(value) && value >= 0,
        _ => !float.IsNaN(value) && !float.IsInfinity(value)
    };

    private static bool StartsWithAny(string text, params string[] prefixes)
        => prefixes.Any(prefix => text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    private static bool ContainsAny(string text, params string[] needles)
    {
        foreach (var needle in needles)
        {
            if (text.Contains(needle, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
