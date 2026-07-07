using FanTuner.Application.Policies;
using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.ControlLoop;

public sealed class ControlPolicyEngine
{
    private readonly SafetyPolicy _safety;
    private readonly ChannelPolicyResolver _channelResolver;
    private readonly TemperatureSourceResolver _temperatureResolver;

    public ControlPolicyEngine(
        SafetyPolicy safety,
        ChannelPolicyResolver? channelResolver = null,
        TemperatureSourceResolver? temperatureResolver = null)
    {
        _safety = safety;
        _channelResolver = channelResolver ?? new ChannelPolicyResolver();
        _temperatureResolver = temperatureResolver ?? new TemperatureSourceResolver();
    }

    public FanControlPlan BuildPlan(
        TelemetrySnapshot snapshot,
        ControlProfile profile,
        bool isControlSuspended)
    {
        var controllable = snapshot.Fans.Where(f => f.IsControllable && !f.IsGpu).ToList();
        var usePerChannel = profile.ChannelPolicies.Count > 0;

        if (isControlSuspended)
        {
            return CreateSuspendedPlan(controllable, profile.Mode);
        }

        if (!_safety.IsCpuTemperatureValid(snapshot.CpuTemperature))
        {
            return CreateSafetyPlan(controllable, profile.Mode, SafetyState.SensorUnavailable, ControlDutyReason.SafetySensorLost);
        }

        if (_safety.IsOverTemperature(snapshot.Sensors, out _))
        {
            return CreateSafetyPlan(controllable, profile.Mode, SafetyState.OverTemperature, ControlDutyReason.SafetyOverTemperature);
        }

        var targets = new List<FanControlTarget>();
        foreach (var fan in controllable)
        {
            if (usePerChannel)
            {
                var policy = _channelResolver.Resolve(profile, fan);
                targets.Add(BuildChannelTarget(fan, policy, snapshot));
            }
            else
            {
                targets.Add(BuildLegacyTarget(fan, profile, snapshot));
            }
        }

        return new FanControlPlan(targets, profile.Mode, SafetyState.Normal, null);
    }

    public FanControlPlan BuildExitFallbackPlan(IReadOnlyList<FanTelemetry> controllableFans)
    {
        var duty = _safety.GetSafeFallbackDuty();
        var targets = controllableFans
            .Where(f => f.IsControllable && !f.IsGpu)
            .Select(f => new FanControlTarget(
                f.ControllerId,
                f.Index,
                duty,
                ControlDutyReason.SafetyExitFallback,
                ShouldWrite: true))
            .ToList();

        return new FanControlPlan(
            targets,
            ControlMode.Manual,
            SafetyState.Normal,
            "退出前恢复安全转速");
    }

    private FanControlTarget BuildChannelTarget(FanTelemetry fan, FanChannelPolicy policy, TelemetrySnapshot snapshot)
    {
        byte duty;
        ControlDutyReason reason;

        if (policy.Mode == ControlMode.Manual || policy.Role == FanRole.Pump)
        {
            duty = policy.ManualDuty;
            reason = ControlDutyReason.Manual;
        }
        else
        {
            var temperature = _temperatureResolver.Resolve(policy.TemperatureSource, snapshot);
            if (!temperature.IsValid)
            {
                duty = _safety.GetSafeFallbackDuty();
                reason = ControlDutyReason.SafetySensorLost;
            }
            else
            {
                duty = FanCurveCalculator.CalculateDuty(policy.Curve, temperature.Value, fan.LastAppliedDuty);
                reason = ControlDutyReason.Curve;
            }
        }

        duty = ClampDuty(duty, policy.MinimumDuty, policy.MaximumDuty);
        return new FanControlTarget(fan.ControllerId, fan.Index, duty, reason, ShouldWrite: true);
    }

    private static FanControlTarget BuildLegacyTarget(FanTelemetry fan, ControlProfile profile, TelemetrySnapshot snapshot)
    {
        var curve = profile.FanCurves.ElementAtOrDefault(fan.Index)
                    ?? profile.FanCurves.FirstOrDefault()
                    ?? new FanCurve();

        var (duty, reason) = profile.Mode switch
        {
            ControlMode.Manual => (profile.ManualDuty, ControlDutyReason.Manual),
            ControlMode.Curve => (
                FanCurveCalculator.CalculateDuty(curve, snapshot.CpuTemperature.Value, fan.LastAppliedDuty),
                ControlDutyReason.Curve),
            _ => (profile.ManualDuty, ControlDutyReason.Manual)
        };

        return new FanControlTarget(fan.ControllerId, fan.Index, duty, reason, ShouldWrite: true);
    }

    private FanControlPlan CreateSuspendedPlan(IReadOnlyList<FanTelemetry> controllable, ControlMode mode)
    {
        var targets = controllable
            .Select(f => new FanControlTarget(
                f.ControllerId,
                f.Index,
                f.LastAppliedDuty,
                ControlDutyReason.Suspended,
                ShouldWrite: false))
            .ToList();

        return new FanControlPlan(targets, mode, SafetyState.ControlSuspended, _safety.DescribeSafetyState(SafetyState.ControlSuspended));
    }

    private FanControlPlan CreateSafetyPlan(
        IReadOnlyList<FanTelemetry> controllable,
        ControlMode mode,
        SafetyState safety,
        ControlDutyReason reason)
    {
        var duty = _safety.GetSafeFallbackDuty();
        var targets = controllable
            .Select(f => new FanControlTarget(f.ControllerId, f.Index, duty, reason, ShouldWrite: true))
            .ToList();

        return new FanControlPlan(targets, mode, safety, _safety.DescribeSafetyState(safety));
    }

    private static byte ClampDuty(byte duty, byte minimum, byte maximum)
        => Math.Clamp(duty, minimum, maximum);
}
