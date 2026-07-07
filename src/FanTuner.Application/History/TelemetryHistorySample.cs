namespace FanTuner.Application.History;

public sealed record FanHistorySample(
    string ChannelId,
    string DisplayName,
    float SpeedRpm,
    byte DutyPercent,
    bool IsPump);

public sealed record TelemetryHistorySample(
    DateTimeOffset Timestamp,
    float CpuTemperatureCelsius,
    float? GpuTemperatureCelsius,
    float? CpuPowerWatts,
    float? GpuPowerWatts,
    float AverageFanSpeedRpm,
    byte AverageFanDutyPercent,
    IReadOnlyList<FanHistorySample> Fans);
