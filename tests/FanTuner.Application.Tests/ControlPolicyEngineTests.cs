using FanTuner.Application.ControlLoop;
using FanTuner.Application.Policies;
using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Tests;

public sealed class ControlPolicyEngineTests
{
    private readonly ControlPolicyEngine _engine = new(new SafetyPolicy());

    [Fact]
    public void BuildPlan_manual_mode_uses_manual_duty()
    {
        var snapshot = CreateSnapshot(cpuTemp: 55f, fanDuty: 40);
        var profile = new ControlProfile { Mode = ControlMode.Manual, ManualDuty = 65 };

        var plan = _engine.BuildPlan(snapshot, profile, isControlSuspended: false);

        Assert.Equal(SafetyState.Normal, plan.Safety);
        Assert.Single(plan.Targets);
        Assert.Equal(65, plan.Targets[0].TargetDuty);
        Assert.Equal(ControlDutyReason.Manual, plan.Targets[0].Reason);
    }

    [Fact]
    public void BuildPlan_curve_mode_interpolates_duty()
    {
        var snapshot = CreateSnapshot(cpuTemp: 60f, fanDuty: 40);
        var profile = new ControlProfile
        {
            Mode = ControlMode.Curve,
            FanCurves = [DefaultFanCurves.CreateBalancedCurve()]
        };

        var plan = _engine.BuildPlan(snapshot, profile, isControlSuspended: false);

        Assert.Equal(SafetyState.Normal, plan.Safety);
        Assert.Equal(41, plan.Targets[0].TargetDuty);
        Assert.Equal(ControlDutyReason.Curve, plan.Targets[0].Reason);
    }

    [Fact]
    public void BuildPlan_over_temperature_uses_safe_fallback()
    {
        var sensors = new List<SensorReading>
        {
            new()
            {
                Identifier = "cpu",
                Name = "CCD1",
                HardwareName = "CPU",
                Type = SensorType.Temperature,
                Value = 96f,
                IsValid = true
            }
        };

        var snapshot = new TelemetrySnapshot(
            sensors,
            new CpuTemperatureSnapshot(62f, "CCD 平均"),
            [CreateFan()],
            [],
            DateTimeOffset.UtcNow);

        var plan = _engine.BuildPlan(snapshot, new ControlProfile(), isControlSuspended: false);

        Assert.Equal(SafetyState.OverTemperature, plan.Safety);
        Assert.Equal(80, plan.Targets[0].TargetDuty);
        Assert.Equal(ControlDutyReason.SafetyOverTemperature, plan.Targets[0].Reason);
    }

    [Fact]
    public void BuildPlan_invalid_cpu_temperature_uses_sensor_fallback()
    {
        var snapshot = CreateSnapshot(cpuTemp: 0f, fanDuty: 30);
        var plan = _engine.BuildPlan(snapshot, new ControlProfile { Mode = ControlMode.Curve }, isControlSuspended: false);

        Assert.Equal(SafetyState.SensorUnavailable, plan.Safety);
        Assert.Equal(80, plan.Targets[0].TargetDuty);
        Assert.Equal(ControlDutyReason.SafetySensorLost, plan.Targets[0].Reason);
    }

    [Fact]
    public void BuildPlan_suspended_skips_writes()
    {
        var snapshot = CreateSnapshot(cpuTemp: 50f, fanDuty: 40);
        var plan = _engine.BuildPlan(snapshot, new ControlProfile { Mode = ControlMode.Manual, ManualDuty = 90 }, isControlSuspended: true);

        Assert.Equal(SafetyState.ControlSuspended, plan.Safety);
        Assert.False(plan.Targets[0].ShouldWrite);
        Assert.Equal(ControlDutyReason.Suspended, plan.Targets[0].Reason);
    }

    private static TelemetrySnapshot CreateSnapshot(float cpuTemp, byte fanDuty)
        => new(
            [],
            new CpuTemperatureSnapshot(cpuTemp, "CCD 平均"),
            [CreateFan(fanDuty)],
            [],
            DateTimeOffset.UtcNow);

    private static FanTelemetry CreateFan(byte duty = 40, byte lastApplied = 40)
        => new(
            "ctrl:mb",
            0,
            "Fan #1",
            "CPU 风扇",
            duty,
            1200,
            lastApplied,
            "Valid",
            IsControllable: true,
            IsGpu: false,
            IsPump: false,
            FanRole.Cpu);
}
