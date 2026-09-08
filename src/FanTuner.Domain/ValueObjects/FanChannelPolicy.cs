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
    public byte MinimumDuty { get; set; } = 20;
    public byte MaximumDuty { get; set; } = 100;
    public AirflowRole AirflowRole { get; set; } = AirflowRole.Unknown;
    public FanMountLocation MountLocation { get; set; } = FanMountLocation.Unknown;

    private int _airflowDutyOffset;

    public int AirflowDutyOffset
    {
        get => _airflowDutyOffset;
        set => _airflowDutyOffset = Math.Clamp(value, -20, 20);
    }
}
