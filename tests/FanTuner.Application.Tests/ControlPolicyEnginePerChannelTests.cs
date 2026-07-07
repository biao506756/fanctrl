using FanTuner.Application.ControlLoop;
using FanTuner.Application.Policies;
using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Tests;

public sealed class ControlPolicyEnginePerChannelTests
{
    private readonly ControlPolicyEngine _engine = new(new SafetyPolicy());

    [Fact]
    public void BuildPlan_pump_uses_fixed_manual_duty_not_global_manual()
    {
        var profile = CreatePerChannelProfile();
        var snapshot = CreateSnapshot(
            cpuTemp: 55f,
            fans:
            [
                CreateFan("ctrl:mb", 0, FanRole.Cpu, 40),
                CreateFan("ctrl:mb", 1, FanRole.Pump, 65)
            ]);

        profile.Mode = ControlMode.Manual;
        profile.ManualDuty = 30;

        var plan = _engine.BuildPlan(snapshot, profile, isControlSuspended: false);

        var pumpTarget = plan.Targets.Single(t => t.FanIndex == 1);
        Assert.Equal(70, pumpTarget.TargetDuty);
        Assert.Equal(ControlDutyReason.Manual, pumpTarget.Reason);
    }

    [Fact]
    public void BuildPlan_pump_never_below_minimum_duty()
    {
        var profile = CreatePerChannelProfile();
        profile.ChannelPolicies.Single(p => p.Role == FanRole.Pump).ManualDuty = 40;

        var snapshot = CreateSnapshot(
            cpuTemp: 55f,
            fans: [CreateFan("ctrl:mb", 1, FanRole.Pump, 65)]);

        var plan = _engine.BuildPlan(snapshot, profile, isControlSuspended: false);

        Assert.Equal(DefaultFanPolicyFactory.PumpMinimumDuty, plan.Targets[0].TargetDuty);
    }

    [Fact]
    public void BuildPlan_chassis_uses_max_cpu_gpu_temperature_for_curve()
    {
        var profile = CreatePerChannelProfile();
        var snapshot = new TelemetrySnapshot(
            [
                new SensorReading
                {
                    Identifier = "gpu/core",
                    Name = "GPU Core",
                    HardwareName = "NVIDIA GeForce GTX 1660 SUPER",
                    Type = SensorType.Temperature,
                    Value = 72f,
                    IsValid = true
                }
            ],
            new CpuTemperatureSnapshot(50f, "CCD 平均"),
            [CreateFan("ctrl:mb", 3, FanRole.Chassis, 35)],
            [],
            DateTimeOffset.UtcNow);

        var plan = _engine.BuildPlan(snapshot, profile, isControlSuspended: false);

        Assert.Equal(ControlDutyReason.Curve, plan.Targets[0].Reason);
        Assert.True(plan.Targets[0].TargetDuty > 35);
    }

    private static ControlProfile CreatePerChannelProfile()
    {
        var profile = new ControlProfile
        {
            Mode = ControlMode.Curve,
            FanCurves = [DefaultFanCurves.CreateBalancedCurve()]
        };

        profile.ChannelPolicies.Add(DefaultFanPolicyFactory.CreateForRole("ctrl:mb", 0, "CPU 风扇", FanRole.Cpu, profile));
        profile.ChannelPolicies.Add(DefaultFanPolicyFactory.CreateForRole("ctrl:mb", 1, "水泵", FanRole.Pump, profile));
        profile.ChannelPolicies.Add(DefaultFanPolicyFactory.CreateForRole("ctrl:mb", 3, "机箱风扇 1", FanRole.Chassis, profile));

        return profile;
    }

    private static TelemetrySnapshot CreateSnapshot(float cpuTemp, IReadOnlyList<FanTelemetry> fans)
        => new([], new CpuTemperatureSnapshot(cpuTemp, "CCD 平均"), fans, [], DateTimeOffset.UtcNow);

    private static FanTelemetry CreateFan(string controllerId, int index, FanRole role, byte lastApplied)
        => new(
            controllerId,
            index,
            $"Fan #{index}",
            role.ToString(),
            lastApplied,
            1200,
            lastApplied,
            "Valid",
            IsControllable: true,
            IsGpu: false,
            IsPump: role == FanRole.Pump,
            role);
}
