namespace FanTuner.Domain.ValueObjects;

public sealed record TelemetrySnapshot(
    IReadOnlyList<SensorReading> Sensors,
    CpuTemperatureSnapshot CpuTemperature,
    IReadOnlyList<FanTelemetry> Fans,
    IReadOnlyList<TelemetryMetric> Metrics,
    DateTimeOffset Timestamp);
