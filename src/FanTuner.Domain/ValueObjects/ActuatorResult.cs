namespace FanTuner.Domain.ValueObjects;

using FanTuner.Domain.Enums;

public sealed record ActuatorResult(
    IReadOnlyList<ActuatorChannelResult> Channels,
    bool IsControlSuspended);
