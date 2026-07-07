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
            .Where(m => predicate?.Invoke(m) ?? true)
            .OrderByDescending(m => m.Value)
            .FirstOrDefault();
    }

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
