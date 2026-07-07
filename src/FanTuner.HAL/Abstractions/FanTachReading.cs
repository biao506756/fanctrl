namespace FanTuner.HAL.Abstractions;

public enum FanTachQuality
{
    Valid,
    Stopped,
    Unavailable,
    Implausible
}

public sealed record FanTachReading(float? Rpm, FanTachQuality Quality);
