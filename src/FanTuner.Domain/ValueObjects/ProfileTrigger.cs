using FanTuner.Domain.Enums;

namespace FanTuner.Domain.ValueObjects;

public sealed class ProfileTrigger
{
    public ProfileTriggerType Type { get; set; } = ProfileTriggerType.Manual;
    public float? TemperatureThresholdCelsius { get; set; }
    public string? ApplicationName { get; set; }
}
