namespace FanTuner.Domain.ValueObjects;

/// <summary>Runtime state carried between curve evaluations (hysteresis / start-stop / smoothing).</summary>
public readonly record struct CurveEvaluation(
    byte Duty,
    bool IsStopped,
    float EffectiveTemperature);
