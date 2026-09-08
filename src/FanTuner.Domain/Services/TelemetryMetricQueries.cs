using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Domain.Services;

public static class TelemetryMetricQueries
{
    public static TelemetryMetric? FindFirst(
        IReadOnlyList<TelemetryMetric> metrics,
        TelemetryMetricGroup group,
        TelemetryMetricType type,
        Func<TelemetryMetric, bool>? predicate = null)
    {
        return metrics
            .Where(m => m is { IsValid: true, Group: var g, Type: var t } && g == group && t == type)
            .Where(IsValueUsable)
            .Where(m => predicate?.Invoke(m) ?? true)
            .OrderByDescending(m => m.Value)
            .FirstOrDefault();
    }

    // A busy logical core is not a substitute for total CPU utilization.
    public static TelemetryMetric? FindCpuTotalLoad(IReadOnlyList<TelemetryMetric> metrics)
        => FindNamed(metrics, TelemetryMetricGroup.Cpu, TelemetryMetricType.Load, "CPU Total", "Total CPU Load", "CPU Total Load");

    public static TelemetryMetric? FindCpuClock(IReadOnlyList<TelemetryMetric> metrics)
        => FindNamed(metrics, TelemetryMetricGroup.Cpu, TelemetryMetricType.Clock, "Core Average", "CPU Core Average", "Average Clock")
            ?? FindFirst(metrics, TelemetryMetricGroup.Cpu, TelemetryMetricType.Clock,
                m => m.SensorName.Contains("Core", StringComparison.OrdinalIgnoreCase));

    public static TelemetryMetric? FindCpuPackagePower(IReadOnlyList<TelemetryMetric> metrics)
        => FindNamed(metrics, TelemetryMetricGroup.Cpu, TelemetryMetricType.Power, "CPU Package", "Package", "CPU Package Power");

    public static TelemetryMetric? FindGpuCoreLoad(IReadOnlyList<TelemetryMetric> metrics)
        => FindNamed(metrics, TelemetryMetricGroup.Gpu, TelemetryMetricType.Load, "GPU Core", "GPU");

    public static TelemetryMetric? FindGpuMemoryLoad(IReadOnlyList<TelemetryMetric> metrics)
        => FindNamed(metrics, TelemetryMetricGroup.Gpu, TelemetryMetricType.Load, "GPU Memory", "GPU Memory Usage");

    public static TelemetryMetric? FindGpuMemoryUsed(IReadOnlyList<TelemetryMetric> metrics)
        => FindNamed(metrics, TelemetryMetricGroup.Gpu, TelemetryMetricType.Data, "GPU Memory Used", "D3D Dedicated Memory Used");

    public static TelemetryMetric? FindGpuMemoryTotal(IReadOnlyList<TelemetryMetric> metrics)
        => FindNamed(metrics, TelemetryMetricGroup.Gpu, TelemetryMetricType.Data, "GPU Memory Total");

    public static TelemetryMetric? FindGpuMemoryAvailable(IReadOnlyList<TelemetryMetric> metrics)
        => FindNamed(metrics, TelemetryMetricGroup.Gpu, TelemetryMetricType.Data, "GPU Memory Free", "GPU Memory Available");

    public static TelemetryMetric? FindGpuPower(IReadOnlyList<TelemetryMetric> metrics)
        => FindNamed(metrics, TelemetryMetricGroup.Gpu, TelemetryMetricType.Power, "GPU Package", "GPU Total", "GPU Board Power", "GPU Power");

    public static TelemetryMetric? FindMemoryLoad(IReadOnlyList<TelemetryMetric> metrics)
        => FindPhysicalMemory(metrics, TelemetryMetricType.Load, "Memory", "Physical Memory", "Memory Load");

    public static TelemetryMetric? FindMemoryUsed(IReadOnlyList<TelemetryMetric> metrics)
        => FindPhysicalMemory(metrics, TelemetryMetricType.Data, "Memory Used", "Physical Memory Used");

    public static TelemetryMetric? FindMemoryAvailable(IReadOnlyList<TelemetryMetric> metrics)
        => FindPhysicalMemory(metrics, TelemetryMetricType.Data, "Memory Available", "Physical Memory Available");

    public static TelemetryMetric? FindMotherboardTemperature(IReadOnlyList<TelemetryMetric> metrics)
        => FindNamed(metrics, TelemetryMetricGroup.Motherboard, TelemetryMetricType.Temperature, "Motherboard", "System", "Mainboard");

    private static TelemetryMetric? FindPhysicalMemory(IReadOnlyList<TelemetryMetric> metrics, TelemetryMetricType type, params string[] names)
        => FindFirst(metrics, TelemetryMetricGroup.Memory, type,
            m => !m.HardwareName.Contains("Virtual", StringComparison.OrdinalIgnoreCase)
                && !m.Id.StartsWith("/vram/", StringComparison.OrdinalIgnoreCase)
                && names.Any(name => string.Equals(m.SensorName.Trim(), name, StringComparison.OrdinalIgnoreCase)));

    private static TelemetryMetric? FindNamed(IReadOnlyList<TelemetryMetric> metrics, TelemetryMetricGroup group,
        TelemetryMetricType type, params string[] names)
    {
        // Priority is semantic, not the largest number among unrelated sensors.
        foreach (var name in names)
        {
            var metric = FindFirst(metrics, group, type,
                m => string.Equals(m.SensorName.Trim(), name, StringComparison.OrdinalIgnoreCase));
            if (metric is not null)
                return metric;
        }

        return null;
    }

    private static bool IsValueUsable(TelemetryMetric metric)
        => float.IsFinite(metric.Value) && (metric.Type switch
        {
            TelemetryMetricType.Load or TelemetryMetricType.FanDuty => metric.Value is >= 0 and <= 100,
            TelemetryMetricType.Temperature => metric.Value is > 0 and < 150,
            TelemetryMetricType.Clock => metric.Value is > 0 and < 10000,
            TelemetryMetricType.Data or TelemetryMetricType.Power or TelemetryMetricType.Current or TelemetryMetricType.FanSpeed => metric.Value >= 0,
            _ => true
        });

    public static string FormatDisplay(TelemetryMetric metric) => metric.Type switch
    {
        TelemetryMetricType.Temperature => $"{metric.Value:F1}°C",
        TelemetryMetricType.Voltage => $"{metric.Value:F2} V",
        TelemetryMetricType.Clock => $"{metric.Value:F0} MHz",
        TelemetryMetricType.Load => $"{metric.Value:F0}%",
        TelemetryMetricType.Power => $"{metric.Value:F1} W",
        TelemetryMetricType.Current => $"{metric.Value:F2} A",
        TelemetryMetricType.FanSpeed => $"{metric.Value:F0} RPM",
        TelemetryMetricType.FanDuty => $"{metric.Value:F0}%",
        _ => $"{metric.Value:F1} {metric.Unit}"
    };

    public static string FormatLabel(TelemetryMetric metric)
        => $"{metric.SensorName}";
}
