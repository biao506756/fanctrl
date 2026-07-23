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
    public void BuildPlan_AllowZeroRpm_first_tick_with_duty_zero_does_not_fake_stopped()
    {
        var profile = CreatePerChannelProfile();
        var policy = profile.ChannelPolicies.Single(p => p.Role == FanRole.Cpu);
        policy.Mode = ControlMode.Curve;
        policy.Curve.AllowZeroRpm = true;
        policy.Curve.StopTemperature = 40f;
        policy.Curve.StartTemperature = 50f;
        policy.Curve.MinDuty = 20;
        policy.Curve.CurvePoints =
        [
            new CurvePoint(40f, 20),
            new CurvePoint(70f, 100)
        ];

        // LastAppliedDuty==0 but no curve state; temperature between stop and start.
        var snapshot = CreateSnapshot(
            cpuTemp: 45f,
            fans: [CreateFan("ctrl:mb", 0, FanRole.Cpu, lastApplied: 0)]);

        var plan = _engine.BuildPlan(snapshot, profile, isControlSuspended: false);

        Assert.Single(plan.Targets);
        Assert.Equal(ControlDutyReason.Curve, plan.Targets[0].Reason);
        Assert.True(plan.Targets[0].TargetDuty > 0);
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

    [Fact]
    public void BuildPlan_multi_source_mixes_configured_temperature_sources()
    {
        // SourceMix: CPU=80°C w=0.7, GPU=60°C w=0.3 → mixed = 74°C。
        var profile = CreatePerChannelProfile();
        var cpuPolicy = profile.ChannelPolicies.Single(p => p.Role == FanRole.Cpu);
        cpuPolicy.Mode = ControlMode.Curve;
        cpuPolicy.TemperatureSource = TemperatureSourceMode.CpuCcdAverage;
        cpuPolicy.Curve = new FanCurve
        {
            MinDuty = 0,
            MaxDuty = 100,
            Hysteresis = 0,
            StepSize = 0,
            ResponseTime = TimeSpan.Zero,
            CurvePoints =
            [
                new CurvePoint(30, 20),
                new CurvePoint(80, 100)
            ],
            SourceMix =
            [
                new TemperatureSourceWeight("CpuCcdAverage", 0.7),
                new TemperatureSourceWeight("GpuCore", 0.3)
            ]
        };

        var snapshot = new TelemetrySnapshot(
            [
                new SensorReading
                {
                    Identifier = "gpu/core",
                    Name = "GPU Core",
                    HardwareName = "NVIDIA GeForce RTX 4070",
                    Type = SensorType.Temperature,
                    Value = 60f,
                    IsValid = true
                }
            ],
            new CpuTemperatureSnapshot(80f, "CCD 平均"),
            [CreateFan("ctrl:mb", 0, FanRole.Cpu, 40)],
            [],
            DateTimeOffset.UtcNow);

        var plan = _engine.BuildPlan(snapshot, profile, isControlSuspended: false);

        var target = plan.Targets.Single(t => t.FanIndex == 0);
        Assert.Equal(ControlDutyReason.Curve, target.Reason);
        // 74°C on (30→20, 80→100) → 20 + 0.88*80 = 90.4 → 90
        Assert.Equal(90, target.TargetDuty);
    }

    [Fact]
    public void BuildPlan_single_source_unchanged_when_curve_has_no_SourceMix()
    {
        // 回归：无 SourceMix 时仍走单源 Evaluate，行为不变。
        var profile = CreatePerChannelProfile();
        var cpuPolicy = profile.ChannelPolicies.Single(p => p.Role == FanRole.Cpu);
        cpuPolicy.Mode = ControlMode.Curve;
        cpuPolicy.TemperatureSource = TemperatureSourceMode.CpuCcdAverage;
        cpuPolicy.Curve = new FanCurve
        {
            MinDuty = 0,
            MaxDuty = 100,
            Hysteresis = 0,
            StepSize = 0,
            ResponseTime = TimeSpan.Zero,
            CurvePoints =
            [
                new CurvePoint(30, 20),
                new CurvePoint(80, 100)
            ]
        };

        var snapshot = CreateSnapshot(cpuTemp: 80f, fans: [CreateFan("ctrl:mb", 0, FanRole.Cpu, 40)]);

        var plan = _engine.BuildPlan(snapshot, profile, isControlSuspended: false);

        var target = plan.Targets.Single(t => t.FanIndex == 0);
        Assert.Equal(ControlDutyReason.Curve, target.Reason);
        Assert.Equal(100, target.TargetDuty); // 80°C → 100%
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
