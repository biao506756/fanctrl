using FanTuner.Application.ControlLoop;
using FanTuner.Application.Policies;
using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Tests;

public sealed class SmartAirflowFeedbackTests
{
    [Theory]
    [InlineData(AirflowRole.Intake, 0, 65)]
    [InlineData(AirflowRole.Intake, 10, 75)]
    [InlineData(AirflowRole.Exhaust, -10, 50)]
    [InlineData(AirflowRole.Radiator, 10, 70)]
    public void Constant_temperature_converges_without_accumulating_offsets(
        AirflowRole role, int offset, byte expected)
    {
        var policy = CreatePolicy(role, offset);
        var engine = new ControlPolicyEngine(new SafetyPolicy());
        var profile = new ControlProfile { UseSmartAirflow = true, ChannelPolicies = [policy] };
        byte previous = 40;

        for (var tick = 0; tick < 150; tick++)
        {
            var target = engine.BuildPlan(Snapshot(previous), profile, false).Targets.Single();
            Assert.InRange(Math.Abs(target.TargetDuty - previous), 0, 1);
            previous = target.TargetDuty;
        }

        // Hysteresis permits settling one percentage point short of the target.
        Assert.InRange(previous, expected - 1, expected + 1);
    }

    [Fact]
    public void Cooling_intake_reduces_duty_despite_positive_boost()
    {
        var engine = new ControlPolicyEngine(new SafetyPolicy());
        var profile = new ControlProfile
        {
            UseSmartAirflow = true,
            ChannelPolicies = [CreatePolicy(AirflowRole.Intake, 0)]
        };

        var target = engine.BuildPlan(Snapshot(90), profile, false).Targets.Single();

        Assert.Equal(89, target.TargetDuty);
    }

    [Fact]
    public void Chipset_retains_its_selected_temperature_source()
    {
        var policy = CreatePolicy(AirflowRole.Radiator, 0);
        policy.Role = FanRole.Chipset;
        policy.TemperatureSource = TemperatureSourceMode.Chipset;
        policy.Curve.StepSize = 0;
        var snapshot = Snapshot(40) with
        {
            Sensors = [new SensorReading
            {
                Identifier = "chipset", Name = "Chipset", HardwareName = "Nuvoton",
                Type = SensorType.Temperature, Value = 80, IsValid = true
            }]
        };
        var profile = new ControlProfile { UseSmartAirflow = true, ChannelPolicies = [policy] };

        var target = new ControlPolicyEngine(new SafetyPolicy()).BuildPlan(snapshot, profile, false).Targets.Single();

        Assert.Equal(80, target.TargetDuty);
        Assert.Equal(ControlDutyReason.Curve, target.Reason);
    }

    [Fact]
    public void Detected_pump_with_stale_low_maximum_still_produces_a_safe_plan()
    {
        var policy = CreatePolicy(AirflowRole.Intake, 0);
        policy.MaximumDuty = 50;
        policy.ManualDuty = 40;
        var snapshot = Snapshot(40);
        snapshot = snapshot with { Fans = [snapshot.Fans[0] with { IsPump = true }] };
        var profile = new ControlProfile { UseSmartAirflow = true, ChannelPolicies = [policy] };

        var target = new ControlPolicyEngine(new SafetyPolicy()).BuildPlan(snapshot, profile, false).Targets.Single();

        Assert.Equal(60, target.TargetDuty);
        Assert.Equal(ControlDutyReason.Manual, target.Reason);
    }

    [Fact]
    public void Exhaust_includes_named_super_io_system_temperature()
    {
        var policy = CreatePolicy(AirflowRole.Exhaust, 0);
        policy.Curve.StepSize = 0;
        var snapshot = Snapshot(40) with
        {
            Sensors = [new SensorReading
            {
                Identifier = "/lpc/nct6796d/temperature/1", Name = "System",
                HardwareName = "Nuvoton NCT6796D-R",
                Type = SensorType.Temperature, Value = 80, IsValid = true
            }]
        };
        var profile = new ControlProfile { UseSmartAirflow = true, ChannelPolicies = [policy] };

        var target = new ControlPolicyEngine(new SafetyPolicy()).BuildPlan(snapshot, profile, false).Targets.Single();

        Assert.Equal(80, target.TargetDuty);
    }

    private static FanChannelPolicy CreatePolicy(AirflowRole role, int offset) => new()
    {
        ChannelId = "ctrl:mb:0",
        Role = FanRole.Chassis,
        Mode = ControlMode.Curve,
        AirflowRole = role,
        AirflowDutyOffset = offset,
        MinimumDuty = 20,
        MaximumDuty = 100,
        Curve = new FanCurve
        {
            Hysteresis = 2,
            StepSize = 1,
            CurvePoints = [new CurvePoint(20, 20), new CurvePoint(100, 100)]
        }
    };

    private static TelemetrySnapshot Snapshot(byte previous) => new(
        [], new CpuTemperatureSnapshot(60, "CPU"),
        [new FanTelemetry("ctrl:mb", 0, "Fan", "Fan", previous, 1200, previous,
            "Valid", true, false, false, FanRole.Chassis)],
        [], DateTimeOffset.UtcNow);
}
