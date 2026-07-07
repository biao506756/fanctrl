namespace FanTuner.Domain.ValueObjects;

using FanTuner.Domain.Enums;

public sealed record FanTelemetry(
    string ControllerId,
    int Index,
    string Name,
    string DisplayName,
    byte CurrentDuty,
    float CurrentSpeed,
    byte LastAppliedDuty,
    string TachQuality,
    bool IsControllable,
    bool IsGpu,
    bool IsPump,
    FanRole Role);
