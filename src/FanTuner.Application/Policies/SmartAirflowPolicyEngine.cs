using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Policies;

public sealed class SmartAirflowPolicyEngine
{
    private const int IntakeDutyBoost = 5;
    private readonly TemperatureSourceResolver _temperatureResolver;

    public SmartAirflowPolicyEngine(TemperatureSourceResolver temperatureResolver)
    {
        _temperatureResolver = temperatureResolver;
    }

    public byte ResolveDuty(
        FanChannelPolicy policy,
        FanTelemetry fan,
        TelemetrySnapshot snapshot,
        byte fallbackDuty)
    {
        var duty = ResolveRawDuty(policy, snapshot);
        if (duty is null)
            return fallbackDuty;

        duty = FanCurveCalculator.ApplySmoothing(
            duty.Value, fan.LastAppliedDuty, policy.Curve.Hysteresis, policy.Curve.StepSize);
        return Math.Clamp(duty.Value, policy.MinimumDuty, policy.MaximumDuty);
    }

    /// <summary>Calculates the airflow target before hysteresis/step smoothing.</summary>
    public byte? ResolveRawDuty(FanChannelPolicy policy, TelemetrySnapshot snapshot)
    {
        var temperature = ResolveTemperature(policy.AirflowRole, snapshot);
        if (!temperature.IsValid)
            return null;

        // Offsets belong to the target, not the previous tick's smoothed output.
        var duty = FanCurveCalculator.CalculateDuty(policy.Curve, temperature.Value);
        if (policy.AirflowRole == AirflowRole.Intake)
            duty = (byte)Math.Min(100, duty + IntakeDutyBoost);

        duty = (byte)Math.Clamp(duty + policy.AirflowDutyOffset, 0, 100);
        return Math.Clamp(duty, policy.MinimumDuty, policy.MaximumDuty);
    }

    public TemperatureResolution ResolveTemperature(AirflowRole role, TelemetrySnapshot snapshot)
    {
        var cpu = _temperatureResolver.ResolveAvailable(TemperatureSourceMode.CpuCcdAverage, snapshot);
        var gpu = _temperatureResolver.ResolveAvailable(TemperatureSourceMode.GpuCore, snapshot);

        return role switch
        {
            AirflowRole.Radiator => cpu,
            AirflowRole.Intake => ResolveMax(cpu, gpu),
            AirflowRole.Exhaust => ResolveMax(
                ResolveMax(cpu, gpu),
                _temperatureResolver.ResolveAvailable(TemperatureSourceMode.Motherboard, snapshot)),
            _ => new TemperatureResolution(0f, false, "未标注")
        };
    }

    private static TemperatureResolution ResolveMax(TemperatureResolution first, TemperatureResolution second)
    {
        if (!first.IsValid)
            return second;
        if (!second.IsValid)
            return first;

        return first.Value >= second.Value ? first : second;
    }
}
