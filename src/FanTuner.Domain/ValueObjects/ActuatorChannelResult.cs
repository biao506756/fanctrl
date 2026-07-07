namespace FanTuner.Domain.ValueObjects;

public sealed record ActuatorChannelResult(
    string ControllerId,
    int FanIndex,
    bool WriteSucceeded,
    byte AppliedDuty,
    float CurrentSpeed,
    string TachQuality,
    int ConsecutiveFailures);
