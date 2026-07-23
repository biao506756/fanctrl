using FanTuner.Domain.Enums;

namespace FanTuner.Domain.ValueObjects;

public sealed class FanChannelPolicy
{
    public string ChannelId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public FanRole Role { get; set; } = FanRole.Other;
    public ControlMode Mode { get; set; } = ControlMode.Curve;
    public byte ManualDuty { get; set; } = 50;
    public FanCurve Curve { get; set; } = new();
    public TemperatureSourceMode TemperatureSource { get; set; } = TemperatureSourceMode.CpuCcdAverage;

    /// <summary>Sensor identifier when <see cref="TemperatureSource"/> is <see cref="TemperatureSourceMode.CustomSensor"/>.</summary>
    public string CustomSensorId { get; set; } = string.Empty;

    public byte MinimumDuty { get; set; } = 20;
    public byte MaximumDuty { get; set; } = 100;
}
