using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.HAL;

public readonly record struct CpuTemperatureReading(float Value, string SourceLabel);

public static class CpuTemperatureSelector
{
    public const string CcdAverageLabel = "CCD 平均";

    public static float Select(IReadOnlyList<SensorReading> sensors)
        => SelectDetailed(sensors).Value;

    public static CpuTemperatureReading SelectDetailed(IReadOnlyList<SensorReading> sensors)
    {
        var cpuTemps = sensors
            .Where(s => s.Type == SensorType.Temperature && s is { IsValid: true, Value: > 0 and < 110 })
            .Where(s => IsCpuTemperaturePath(s.Identifier))
            .ToList();

        var ccd1 = FindCcdTemperature(cpuTemps, 1);
        var ccd2 = FindCcdTemperature(cpuTemps, 2);

        if (ccd1.HasValue && ccd2.HasValue)
            return new CpuTemperatureReading((ccd1.Value + ccd2.Value) / 2f, CcdAverageLabel);

        var bundledAverage = FindByName(cpuTemps, "CCDs Average");
        if (bundledAverage.HasValue)
            return new CpuTemperatureReading(bundledAverage.Value, CcdAverageLabel);

        var ccdValues = FindAllCcdTdieTemperatures(cpuTemps);
        if (ccdValues.Count >= 2)
            return new CpuTemperatureReading(ccdValues.Average(), CcdAverageLabel);

        if (ccd1.HasValue)
            return new CpuTemperatureReading(ccd1.Value, "CCD1");

        if (ccd2.HasValue)
            return new CpuTemperatureReading(ccd2.Value, "CCD2");

        if (ccdValues.Count == 1)
            return new CpuTemperatureReading(ccdValues[0], "CCD");

        var stableCpuTemps = cpuTemps
            .Where(s => !IsVolatileCpuSensor(s))
            .Select(s => s.Value)
            .ToList();

        if (stableCpuTemps.Count > 0)
            return new CpuTemperatureReading(stableCpuTemps.Average(), "CPU 平均");

        var fallback = sensors
            .Where(s => s.Type == SensorType.Temperature && s is { IsValid: true, Value: > 0 and < 110 })
            .Where(s => s.Identifier.Contains("temperature", StringComparison.OrdinalIgnoreCase))
            .Select(s => s.Value)
            .ToList();

        return fallback.Count > 0
            ? new CpuTemperatureReading(fallback.Average(), "CPU")
            : new CpuTemperatureReading(0, "—");
    }

    private static float? FindCcdTemperature(IReadOnlyList<SensorReading> sensors, int ccdNumber)
    {
        var match = sensors.FirstOrDefault(s =>
            s.Name.Contains($"CCD{ccdNumber}", StringComparison.OrdinalIgnoreCase)
            && s.Name.Contains("Tdie", StringComparison.OrdinalIgnoreCase));

        return match?.Value;
    }

    private static float? FindByName(IReadOnlyList<SensorReading> sensors, string namePart)
    {
        var match = sensors.FirstOrDefault(s =>
            s.Name.Contains(namePart, StringComparison.OrdinalIgnoreCase));

        return match?.Value;
    }

    private static List<float> FindAllCcdTdieTemperatures(IReadOnlyList<SensorReading> sensors)
    {
        return sensors
            .Where(s => s.Name.Contains("CCD", StringComparison.OrdinalIgnoreCase)
                        && s.Name.Contains("Tdie", StringComparison.OrdinalIgnoreCase)
                        && !s.Name.Contains("Average", StringComparison.OrdinalIgnoreCase)
                        && !s.Name.Contains("Max", StringComparison.OrdinalIgnoreCase))
            .Select(s => s.Value)
            .ToList();
    }

    private static bool IsVolatileCpuSensor(SensorReading sensor)
    {
        if (sensor.Name.Contains("Core (Tctl", StringComparison.OrdinalIgnoreCase)
            || sensor.Name.Contains("Tctl/Tdie", StringComparison.OrdinalIgnoreCase))
            return true;

        if (sensor.Name.Contains("Max", StringComparison.OrdinalIgnoreCase))
            return true;

        return sensor.Identifier.Contains("/clock/", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsCpuTemperaturePath(string identifier)
    {
        if (!identifier.Contains("temperature", StringComparison.OrdinalIgnoreCase))
            return false;

        return identifier.Contains("amdcpu", StringComparison.OrdinalIgnoreCase)
               || identifier.Contains("/cpu/", StringComparison.OrdinalIgnoreCase)
               || identifier.Contains("/cpu-", StringComparison.OrdinalIgnoreCase);
    }
}
