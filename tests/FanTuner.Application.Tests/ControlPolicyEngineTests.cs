using FanTuner.Application.ControlLoop;
using FanTuner.Application.Diagnostics;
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

    [Theory]
    [InlineData(AirflowRole.Radiator, 60)]
    [InlineData(AirflowRole.Intake, 85)]
    [InlineData(AirflowRole.Exhaust, 80)]
    public void BuildPlan_smart_airflow_uses_the_confirmed_channel_role(AirflowRole airflowRole, byte expectedDuty)
    {
        var snapshot = new TelemetrySnapshot(
            [
                CreateTemperatureSensor("gpu-core", "GPU Core", "GPU", 80f),
                CreateTemperatureSensor("board", "System", "Motherboard", 70f)
            ],
            new CpuTemperatureSnapshot(60f, "CCD 平均"),
            [CreateFan(lastApplied: 0)],
            [],
            DateTimeOffset.UtcNow);
        var profile = new ControlProfile
        {
            UseSmartAirflow = true,
            ChannelPolicies =
            [
                CreateSmartPolicy(airflowRole)
            ]
        };

        var plan = _engine.BuildPlan(snapshot, profile, isControlSuspended: false);

        Assert.Equal(expectedDuty, plan.Targets[0].TargetDuty);
    }

    [Fact]
    public void BuildPlan_smart_airflow_ignores_an_invalid_gpu_sensor()
    {
        var snapshot = new TelemetrySnapshot(
            [
                new SensorReading
                {
                    Identifier = "gpu-core",
                    Name = "GPU Core",
                    HardwareName = "GPU",
                    Type = SensorType.Temperature,
                    Value = 99f,
                    IsValid = false
                }
            ],
            new CpuTemperatureSnapshot(60f, "CCD 平均"),
            [CreateFan(lastApplied: 0)],
            [],
            DateTimeOffset.UtcNow);
        var profile = new ControlProfile
        {
            UseSmartAirflow = true,
            ChannelPolicies = [CreateSmartPolicy(AirflowRole.Intake)]
        };

        var plan = _engine.BuildPlan(snapshot, profile, isControlSuspended: false);

        Assert.Equal(65, plan.Targets[0].TargetDuty);
    }

    [Fact]
    public void BuildPlan_hardware_detected_pump_enforces_its_minimum_for_a_stale_saved_policy()
    {
        var pump = new FanTelemetry(
            "ctrl:mb",
            1,
            "Pump #1",
            "水泵",
            20,
            1800,
            20,
            "Valid",
            IsControllable: true,
            IsGpu: false,
            IsPump: true,
            FanRole.Other);
        var snapshot = new TelemetrySnapshot(
            [],
            new CpuTemperatureSnapshot(55f, "CCD 平均"),
            [pump],
            [],
            DateTimeOffset.UtcNow);
        var profile = new ControlProfile
        {
            ChannelPolicies =
            [
                new FanChannelPolicy
                {
                    ChannelId = "ctrl:mb:1",
                    DisplayName = "错误保存的水泵策略",
                    Role = FanRole.Other,
                    Mode = ControlMode.Manual,
                    ManualDuty = 20,
                    MinimumDuty = 20,
                    MaximumDuty = 100
                }
            ]
        };

        var plan = _engine.BuildPlan(snapshot, profile, isControlSuspended: false);

        Assert.Equal((byte)60, plan.Targets[0].TargetDuty);
        Assert.Equal(FanRole.Pump, profile.ChannelPolicies[0].Role);
    }

    [Fact]
    public void BuildPlan_applies_a_temporary_debug_override_after_normal_policy_calculation()
    {
        var snapshot = CreateSnapshot(cpuTemp: 55f, fanDuty: 40);
        var profile = new ControlProfile { Mode = ControlMode.Manual, ManualDuty = 35 };
        var debugOverride = CreateDebugOverride(targetDuty: 70);

        var plan = _engine.BuildPlan(snapshot, profile, isControlSuspended: false, debugOverride);

        Assert.Equal(SafetyState.Normal, plan.Safety);
        Assert.Equal((byte)70, plan.Targets[0].TargetDuty);
        Assert.Equal(ControlDutyReason.DebugOverride, plan.Targets[0].Reason);
    }

    [Fact]
    public void BuildPlan_safety_fallback_wins_over_a_temporary_debug_override()
    {
        var snapshot = new TelemetrySnapshot(
            [CreateTemperatureSensor("cpu", "CCD1", "CPU", 96f)],
            new CpuTemperatureSnapshot(62f, "CCD 平均"),
            [CreateFan()],
            [],
            DateTimeOffset.UtcNow);
        var debugOverride = CreateDebugOverride(targetDuty: 20);

        var plan = _engine.BuildPlan(snapshot, new ControlProfile(), isControlSuspended: false, debugOverride);

        Assert.Equal(SafetyState.OverTemperature, plan.Safety);
        Assert.Equal((byte)80, plan.Targets[0].TargetDuty);
        Assert.Equal(ControlDutyReason.SafetyOverTemperature, plan.Targets[0].Reason);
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

    private static FanChannelPolicy CreateSmartPolicy(AirflowRole airflowRole) => new()
    {
        ChannelId = "ctrl:mb:0",
        DisplayName = "CPU 风扇",
        Role = FanRole.Chassis,
        Mode = ControlMode.Curve,
        MinimumDuty = 20,
        MaximumDuty = 100,
        AirflowRole = airflowRole,
        Curve = new FanCurve
        {
            MinDuty = 0,
            MaxDuty = 100,
            Hysteresis = 0,
            StepSize = 0,
            CurvePoints =
            [
                new CurvePoint(0, 0),
                new CurvePoint(100, 100)
            ]
        }
    };

    private static SensorReading CreateTemperatureSensor(string identifier, string name, string hardwareName, float value) => new()
    {
        Identifier = identifier,
        Name = name,
        HardwareName = hardwareName,
        Type = SensorType.Temperature,
        Value = value,
        IsValid = true
    };

    private static FanDebugOverride CreateDebugOverride(byte targetDuty) => new(
        "ctrl:mb",
        0,
        40,
        targetDuty,
        FanDebugSessionKind.Manual,
        DateTimeOffset.UtcNow,
        DateTimeOffset.UtcNow.AddSeconds(30));
}
