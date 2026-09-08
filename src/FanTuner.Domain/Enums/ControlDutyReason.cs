namespace FanTuner.Domain.Enums;

public enum ControlDutyReason
{
    Manual,
    Curve,
    SmartAirflow,
    DebugOverride,
    SafetyOverTemperature,
    SafetySensorLost,
    SafetyExitFallback,
    Suspended,
    LoadPreCooling,
    CoolingHold,
    QuietAutomatic
}
