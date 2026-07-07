using FanTuner.Domain.Enums;

namespace FanTuner.Domain.ValueObjects;

public sealed record TelemetryMetric(
    string Id,
    string HardwareName,
    string SensorName,
    TelemetryMetricType Type,
    TelemetryMetricGroup Group,
    string Unit,
    float Value,
    bool IsValid);
