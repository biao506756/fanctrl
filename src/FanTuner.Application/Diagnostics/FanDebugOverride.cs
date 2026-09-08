namespace FanTuner.Application.Diagnostics;

public enum FanDebugSessionKind
{
    Identification,
    Manual
}

public sealed record FanDebugOverride(
    string ControllerId,
    int FanIndex,
    byte BaselineDuty,
    byte TargetDuty,
    FanDebugSessionKind Kind,
    DateTimeOffset StartedAt,
    DateTimeOffset ExpiresAt);

public sealed record FanDebugSessionState(
    FanDebugOverride? ActiveOverride,
    string? LastEndReason);
