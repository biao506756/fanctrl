namespace FanTuner.Domain.Enums;

public enum SafetyState
{
    Normal,
    OverTemperature,
    SensorUnavailable,
    ActuatorDegraded,
    PumpDegraded,
    ControlSuspended
}
