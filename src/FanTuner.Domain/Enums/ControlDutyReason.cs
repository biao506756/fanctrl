namespace FanTuner.Domain.Enums;

public enum ControlDutyReason
{
    Manual,
    Curve,
    SafetyOverTemperature,
    SafetySensorLost,
    SafetyExitFallback,
    Suspended
}
