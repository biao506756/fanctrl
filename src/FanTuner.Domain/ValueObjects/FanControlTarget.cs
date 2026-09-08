namespace FanTuner.Domain.ValueObjects;

using FanTuner.Domain.Enums;

public sealed record FanControlTarget(
    string ControllerId,
    int FanIndex,
    byte TargetDuty,
    ControlDutyReason Reason,
    bool ShouldWrite,
    float? TemperatureCelsius = null,
    string? TemperatureSource = null);
