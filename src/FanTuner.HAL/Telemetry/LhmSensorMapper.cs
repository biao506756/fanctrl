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

            if (!IsValueInRange(type, sensor.Value))
                continue;

            metrics.Add(new TelemetryMetric(
                sensor.Identifier,
                sensor.HardwareName,
                sensor.Name,
                type,
                ResolveGroup(sensor),
                ResolveUnit(type),
                sensor.Value,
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
        _ => TelemetryMetricType.Unknown
    };

    public static TelemetryMetricGroup ResolveGroup(SensorReading sensor)
    {
        var hardware = sensor.HardwareName;
        var name = sensor.Name;

        if (sensor.Type == SensorType.Fan || sensor.Type == SensorType.Control)
            return TelemetryMetricGroup.Fan;

        if (ContainsAny(hardware, "Motherboard", "Mainboard", "ASRock", "ASUS", "MSI", "Gigabyte")
            || ContainsAny(name, "VRM", "PCH", "Chipset", "SOC", "Southbridge", "+12V", "+5V", "+3.3V"))
            return TelemetryMetricGroup.Motherboard;

        if (ContainsAny(hardware, "NVIDIA", "GeForce", "Radeon", "AMD GPU")
            || ContainsAny(name, "GPU", "Graphics"))
            return TelemetryMetricGroup.Gpu;

        if (ContainsAny(hardware, "CPU", "Ryzen", "Intel", "AMD")
            || ContainsAny(name, "CCD", "Core", "Package", "Tctl", "Tdie"))
            return TelemetryMetricGroup.Cpu;

        if (ContainsAny(hardware, "System", "Chipset", "SuperIO", "ITE", "Nuvoton"))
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
        _ => !float.IsNaN(value) && !float.IsInfinity(value)
    };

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
