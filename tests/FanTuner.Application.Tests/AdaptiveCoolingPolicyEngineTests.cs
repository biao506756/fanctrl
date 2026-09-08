using FanTuner.Application.ControlLoop;
using FanTuner.Application.Policies;
using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Tests;

public sealed class AdaptiveCoolingPolicyEngineTests
{
    [Fact]
    public void Sustained_total_cpu_load_pre_cools_before_temperature_rises()
    {
        var engine = new ControlPolicyEngine(new SafetyPolicy());
        var profile = new ControlProfile
        {
            UseLoadAwareCooling = true,
            CoolingPreference = 50,
            ChannelPolicies = [CreatePolicy()]
        };
        var now = DateTimeOffset.UtcNow;
        var cool = engine.BuildPlan(CreateSnapshot(45, 35, now), profile, false).Targets.Single();
        _ = engine.BuildPlan(CreateSnapshot(45, 95, now.AddSeconds(1), cool.TargetDuty), profile, false);
        var loaded = engine.BuildPlan(CreateSnapshot(45, 95, now.AddSeconds(2), cool.TargetDuty), profile, false).Targets.Single();

        Assert.True(loaded.TargetDuty > cool.TargetDuty);
        Assert.Equal(ControlDutyReason.LoadPreCooling, loaded.Reason);
    }

    [Fact]
    public void One_load_spike_is_filtered_and_does_not_jump_to_full_duty()
    {
        var engine = new ControlPolicyEngine(new SafetyPolicy());
        var profile = new ControlProfile
        {
            UseLoadAwareCooling = true,
            CoolingPreference = 50,
            ChannelPolicies = [CreatePolicy()]
        };
        var now = DateTimeOffset.UtcNow;
        var first = engine.BuildPlan(CreateSnapshot(45, 20, now), profile, false).Targets.Single();
        var spike = engine.BuildPlan(CreateSnapshot(45, 100, now.AddSeconds(1), first.TargetDuty), profile, false).Targets.Single();

        Assert.InRange(spike.TargetDuty - first.TargetDuty, 0, 2);
        Assert.NotEqual(ControlDutyReason.SafetyOverTemperature, spike.Reason);
    }

    [Fact]
    public void Disabling_load_aware_cooling_preserves_curve_output()
    {
        var engine = new ControlPolicyEngine(new SafetyPolicy());
        var profile = new ControlProfile
        {
            UseLoadAwareCooling = false,
            ChannelPolicies = [CreatePolicy()]
        };
        var target = engine.BuildPlan(CreateSnapshot(45, 100, DateTimeOffset.UtcNow), profile, false).Targets.Single();

        Assert.Equal((byte)35, target.TargetDuty);
        Assert.Equal(ControlDutyReason.Curve, target.Reason);
    }

    [Fact]
    public void Safety_plan_bypasses_pre_response_and_keeps_fallback()
    {
        var engine = new ControlPolicyEngine(new SafetyPolicy());
        var profile = new ControlProfile { UseLoadAwareCooling = true, ChannelPolicies = [CreatePolicy()] };
        var snapshot = CreateSnapshot(96, 100, DateTimeOffset.UtcNow) with
        {
            Sensors = [new SensorReading
            {
                Identifier = "cpu-temp",
                Name = "CPU Package",
                HardwareName = "CPU",
                Type = SensorType.Temperature,
                Value = 96,
                IsValid = true
            }]
        };

        var target = engine.BuildPlan(snapshot, profile, false).Targets.Single();

        Assert.Equal((byte)80, target.TargetDuty);
        Assert.Equal(ControlDutyReason.SafetyOverTemperature, target.Reason);
    }

    [Fact]
    public void Sustained_boost_does_not_accumulate_on_a_smoothed_feedback_value()
    {
        var engine = new ControlPolicyEngine(new SafetyPolicy());
        var profile = new ControlProfile
        {
            UseLoadAwareCooling = true,
            CoolingPreference = 100,
            ChannelPolicies = [CreateSteadyPolicy()]
        };
        var now = DateTimeOffset.UtcNow;
        byte previous = 40;
        for (var tick = 0; tick < 60; tick++)
        {
            var target = engine.BuildPlan(
                CreateSnapshot(45, 100, now.AddSeconds(tick), previous), profile, false).Targets.Single();
            previous = target.TargetDuty;
        }

        Assert.InRange(previous, 40, 65);
    }

    private static FanChannelPolicy CreatePolicy() => new()
    {
        ChannelId = "ctrl:mb:0",
        Role = FanRole.Cpu,
        Mode = ControlMode.Curve,
        Curve = new FanCurve
        {
            MinDuty = 20,
            MaxDuty = 100,
            Hysteresis = 0,
            StepSize = 100,
            CurvePoints = [new CurvePoint(20, 35), new CurvePoint(90, 35)]
        }
    };

    private static FanChannelPolicy CreateSteadyPolicy() => new()
    {
        ChannelId = "ctrl:mb:0",
        Role = FanRole.Cpu,
        Mode = ControlMode.Curve,
        Curve = new FanCurve
        {
            MinDuty = 20,
            MaxDuty = 100,
            Hysteresis = 0,
            StepSize = 3,
            CurvePoints = [new CurvePoint(20, 40), new CurvePoint(90, 40)]
        }
    };

    private static TelemetrySnapshot CreateSnapshot(
        float temperature,
        float load,
        DateTimeOffset timestamp,
        byte lastApplied = 35)
        => new(
            [],
            new CpuTemperatureSnapshot(temperature, "CCD 平均"),
            [new FanTelemetry("ctrl:mb", 0, "CPU", "CPU 风扇", lastApplied, 900, lastApplied,
                "Valid", true, false, false, FanRole.Cpu)],
            [new TelemetryMetric("cpu-total", "CPU", "CPU Total", TelemetryMetricType.Load,
                TelemetryMetricGroup.Cpu, "%", load, true)],
            timestamp);
}
