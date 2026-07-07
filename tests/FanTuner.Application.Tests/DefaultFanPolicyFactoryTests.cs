using FanTuner.Application.Policies;
using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Tests;

public sealed class DefaultFanPolicyFactoryTests
{
    [Fact]
    public void CreateForRole_pump_defaults_to_manual_70_with_min_60()
    {
        var policy = DefaultFanPolicyFactory.CreateForRole("ctrl:mb", 1, "水泵", FanRole.Pump);

        Assert.Equal(ControlMode.Manual, policy.Mode);
        Assert.Equal(70, policy.ManualDuty);
        Assert.Equal(60, policy.MinimumDuty);
        Assert.Equal(TemperatureSourceMode.Fixed, policy.TemperatureSource);
    }

    [Fact]
    public void CreateForRole_chassis_defaults_to_max_cpu_gpu_curve()
    {
        var policy = DefaultFanPolicyFactory.CreateForRole("ctrl:mb", 3, "机箱风扇 1", FanRole.Chassis);

        Assert.Equal(ControlMode.Curve, policy.Mode);
        Assert.Equal(TemperatureSourceMode.MaxCpuGpu, policy.TemperatureSource);
    }

    [Fact]
    public void Normalize_pump_enforces_minimum_even_if_config_lower()
    {
        var policy = new FanChannelPolicy
        {
            Role = FanRole.Pump,
            ManualDuty = 30,
            MinimumDuty = 20
        };

        DefaultFanPolicyFactory.Normalize(policy);

        Assert.Equal(60, policy.MinimumDuty);
        Assert.Equal(60, policy.ManualDuty);
    }
}
