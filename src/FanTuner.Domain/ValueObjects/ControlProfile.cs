using FanTuner.Domain.Enums;

namespace FanTuner.Domain.ValueObjects;

public sealed class ControlProfile
{
    public string Name { get; set; } = "Default";
    public bool IsActive { get; set; }
    public ControlMode Mode { get; set; } = ControlMode.Curve;
    public byte ManualDuty { get; set; } = 50;
    public ProfileTrigger SwitchTrigger { get; set; } = new();
    public List<FanCurve> FanCurves { get; set; } = [new FanCurve()];
    public List<FanChannelPolicy> ChannelPolicies { get; set; } = [];
}
