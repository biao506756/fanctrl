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
    public bool UseSmartAirflow { get; set; }

    /// <summary>
    /// Controls how strongly CPU load and temperature trend can pre-cool fans.
    /// 0 is quieter and 100 is cooler; 50 is the default balance.
    /// </summary>
    public int CoolingPreference
    {
        get => _coolingPreference;
        set => _coolingPreference = Math.Clamp(value, 0, 100);
    }

    /// <summary>Enables load and temperature-trend pre-response in automatic modes.</summary>
    public bool UseLoadAwareCooling { get; set; } = true;

    private int _coolingPreference = 50;
}
