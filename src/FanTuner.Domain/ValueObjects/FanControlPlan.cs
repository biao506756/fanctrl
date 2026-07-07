namespace FanTuner.Domain.ValueObjects;

using FanTuner.Domain.Enums;

public sealed record FanControlPlan(
    IReadOnlyList<FanControlTarget> Targets,
    ControlMode Mode,
    SafetyState Safety,
    string? SafetyMessage);
