using FanTuner.Application.Policies;
using FanTuner.Application.Diagnostics;
using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.ControlLoop;

public sealed class ControlPolicyEngine
{
    private readonly SafetyPolicy _safety;
    private readonly ChannelPolicyResolver _channelResolver;
    private readonly TemperatureSourceResolver _temperatureResolver;
    private readonly SmartAirflowPolicyEngine _smartAirflow;
    private readonly AdaptiveCoolingPolicyEngine _adaptiveCooling;

    public ControlPolicyEngine(
        SafetyPolicy safety,
        ChannelPolicyResolver? channelResolver = null,
        TemperatureSourceResolver? temperatureResolver = null,
        SmartAirflowPolicyEngine? smartAirflow = null,
        AdaptiveCoolingPolicyEngine? adaptiveCooling = null)
    {
        _safety = safety;
        _channelResolver = channelResolver ?? new ChannelPolicyResolver();
        _temperatureResolver = temperatureResolver ?? new TemperatureSourceResolver();
        _smartAirflow = smartAirflow ?? new SmartAirflowPolicyEngine(_temperatureResolver);
        _adaptiveCooling = adaptiveCooling ?? new AdaptiveCoolingPolicyEngine();
    }

    public FanControlPlan BuildPlan(
        TelemetrySnapshot snapshot,
        ControlProfile profile,
        bool isControlSuspended,
        FanDebugOverride? debugOverride = null,
        bool updateAdaptiveState = true)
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
                targets.Add(BuildChannelTarget(fan, policy, profile, snapshot, debugOverride, updateAdaptiveState));
            }
            else
            {
                targets.Add(BuildLegacyTarget(fan, profile, snapshot, debugOverride, updateAdaptiveState));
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

    private FanControlTarget BuildChannelTarget(
        FanTelemetry fan,
        FanChannelPolicy policy,
        ControlProfile profile,
        TelemetrySnapshot snapshot,
        FanDebugOverride? debugOverride,
        bool updateAdaptiveState)
    {
        byte duty;
        byte rawDuty = 0;
        ControlDutyReason reason;
        TemperatureResolution temperature = default;

        if (policy.Mode == ControlMode.Manual || policy.Role == FanRole.Pump)
        {
            duty = policy.ManualDuty;
            reason = ControlDutyReason.Manual;
        }
        else
        {
            temperature = _temperatureResolver.Resolve(policy.TemperatureSource, snapshot);
            if (!temperature.IsValid)
            {
                duty = _safety.GetSafeFallbackDuty();
                reason = ControlDutyReason.SafetySensorLost;
            }
            else
            {
                rawDuty = FanCurveCalculator.CalculateDuty(policy.Curve, temperature.Value);
                duty = FanCurveCalculator.ApplySmoothing(
                    rawDuty, fan.LastAppliedDuty, policy.Curve.Hysteresis, policy.Curve.StepSize);
                reason = ControlDutyReason.Curve;
            }
        }

        if (profile.UseSmartAirflow
            && policy.Mode != ControlMode.Manual
            && policy.Role != FanRole.Pump
            && policy.Role != FanRole.Chipset
            && policy.AirflowRole != AirflowRole.Unknown)
        {
            var rawAirflowDuty = _smartAirflow.ResolveRawDuty(policy, snapshot);
            if (rawAirflowDuty is not null)
            {
                rawDuty = rawAirflowDuty.Value;
                duty = FanCurveCalculator.ApplySmoothing(
                    rawDuty, fan.LastAppliedDuty, policy.Curve.Hysteresis, policy.Curve.StepSize);
            }
            else
            {
                duty = _smartAirflow.ResolveDuty(policy, fan, snapshot, duty);
            }
            var airflowTemperature = _smartAirflow.ResolveTemperature(policy.AirflowRole, snapshot);
            if (airflowTemperature.IsValid)
                temperature = airflowTemperature;
            reason = ControlDutyReason.SmartAirflow;
        }

        if (profile.UseLoadAwareCooling
            && policy.Mode != ControlMode.Manual
            && policy.Role is not (FanRole.Pump or FanRole.Chipset)
            && temperature.IsValid)
        {
            var adaptive = _adaptiveCooling.Resolve(
                policy,
                fan,
                snapshot,
                rawDuty,
                profile.CoolingPreference,
                updateAdaptiveState);
            duty = adaptive.TargetDuty;
            if (adaptive.BoostDuty > 0 || adaptive.CpuLoad is not null)
                reason = adaptive.Reason;
        }

        if (Matches(debugOverride, fan))
        {
            duty = ClampDuty(debugOverride!.TargetDuty, policy.MinimumDuty, policy.MaximumDuty);
            reason = ControlDutyReason.DebugOverride;
        }

        duty = ClampDuty(duty, policy.MinimumDuty, policy.MaximumDuty);
        return new FanControlTarget(
            fan.ControllerId,
            fan.Index,
            duty,
            reason,
            ShouldWrite: true,
            TemperatureCelsius: temperature.IsValid ? temperature.Value : null,
            TemperatureSource: temperature.IsValid ? temperature.SourceLabel : null);
    }

    public void ResetAdaptiveState() => _adaptiveCooling.Reset();

    private FanControlTarget BuildLegacyTarget(
        FanTelemetry fan,
        ControlProfile profile,
        TelemetrySnapshot snapshot,
        FanDebugOverride? debugOverride,
        bool updateAdaptiveState)
    {
        var curve = profile.FanCurves.ElementAtOrDefault(fan.Index)
                    ?? profile.FanCurves.FirstOrDefault()
                    ?? new FanCurve();

        byte duty;
        byte rawDuty = 0;
        ControlDutyReason reason;
        if (profile.Mode == ControlMode.Curve)
        {
            rawDuty = FanCurveCalculator.CalculateDuty(curve, snapshot.CpuTemperature.Value);
            duty = FanCurveCalculator.ApplySmoothing(
                rawDuty, fan.LastAppliedDuty, curve.Hysteresis, curve.StepSize);
            reason = ControlDutyReason.Curve;
        }
        else
        {
            duty = profile.ManualDuty;
            reason = ControlDutyReason.Manual;
        }

        var temperature = new TemperatureResolution(
            snapshot.CpuTemperature.Value,
            snapshot.CpuTemperature.Value is > 0 and < 110,
            snapshot.CpuTemperature.SourceLabel);
        if (profile.UseLoadAwareCooling
            && profile.Mode != ControlMode.Manual
            && fan.Role is not (FanRole.Pump or FanRole.Chipset)
            && temperature.IsValid)
        {
            var legacyPolicy = new FanChannelPolicy
            {
                ChannelId = FanChannelIds.Format(fan.ControllerId, fan.Index),
                Role = fan.Role,
                Mode = profile.Mode,
                ManualDuty = profile.ManualDuty,
                Curve = curve,
                MinimumDuty = fan.IsPump ? (byte)60 : (byte)20,
                MaximumDuty = 100
            };
            var adaptive = _adaptiveCooling.Resolve(legacyPolicy, fan, snapshot, rawDuty, profile.CoolingPreference, updateAdaptiveState);
            duty = adaptive.TargetDuty;
            if (adaptive.BoostDuty > 0 || adaptive.CpuLoad is not null)
                reason = adaptive.Reason;
        }

        if (Matches(debugOverride, fan))
        {
            var minimum = fan.IsPump || fan.Role == FanRole.Pump ? (byte)60 : (byte)20;
            duty = ClampDuty(debugOverride!.TargetDuty, minimum, 100);
            reason = ControlDutyReason.DebugOverride;
        }

        return new FanControlTarget(
            fan.ControllerId,
            fan.Index,
            duty,
            reason,
            ShouldWrite: true,
            TemperatureCelsius: temperature.IsValid ? temperature.Value : null,
            TemperatureSource: temperature.IsValid ? temperature.SourceLabel : null);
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

    private static bool Matches(FanDebugOverride? debugOverride, FanTelemetry fan)
        => debugOverride is not null
           && debugOverride.ControllerId.Equals(fan.ControllerId, StringComparison.OrdinalIgnoreCase)
           && debugOverride.FanIndex == fan.Index;
}
