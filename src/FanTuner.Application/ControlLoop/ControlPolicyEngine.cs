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
    private readonly Dictionary<string, CurveEvaluation> _curveState = new(StringComparer.OrdinalIgnoreCase);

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
        var key = FanKey(fan);

        if (policy.Mode == ControlMode.Manual || policy.Role == FanRole.Pump)
        {
            duty = policy.ManualDuty;
            reason = ControlDutyReason.Manual;
            _curveState.Remove(key);
        }
        else
        {
            CurveEvaluation? prior = _curveState.TryGetValue(key, out var previous) ? previous : null;

            IReadOnlyDictionary<string, float>? sourceMix = null;
            if (policy.Curve.SourceMix is { Count: > 0 })
            {
                sourceMix = BuildSourceTemps(policy.Curve.SourceMix, snapshot, policy.CustomSensorId);
            }

            if (sourceMix is { Count: > 0 })
            {
                // Multi-source: weighted mix of the configured temperature sources.
                // The channel's primary TemperatureSource is only a fallback for the
                // all-missing corner case, so its validity does not gate control here.
                var primary = _temperatureResolver.Resolve(policy.TemperatureSource, snapshot, policy.CustomSensorId);
                var fallbackTemp = primary.IsValid ? primary.Value : snapshot.CpuTemperature.Value;
                var evaluation = FanCurveCalculator.Evaluate(policy.Curve, fallbackTemp, sourceMix, prior);
                _curveState[key] = evaluation;
                duty = evaluation.Duty;
                reason = ControlDutyReason.Curve;
            }
            else
            {
                var temperature = _temperatureResolver.Resolve(policy.TemperatureSource, snapshot, policy.CustomSensorId);
                if (!temperature.IsValid)
                {
                    duty = _safety.GetSafeFallbackDuty();
                    reason = ControlDutyReason.SafetySensorLost;
                    _curveState.Remove(key);
                }
                else
                {
                    // No prior curve state: pass null so zero-RPM hysteresis does not treat
                    // LastAppliedDuty==0 as an intentional stop (first-tick false stall).
                    var evaluation = FanCurveCalculator.Evaluate(policy.Curve, temperature.Value, prior);
                    _curveState[key] = evaluation;
                    duty = evaluation.Duty;
                    reason = ControlDutyReason.Curve;
                }
            }
        }

        duty = ClampDuty(duty, policy.MinimumDuty, policy.MaximumDuty, policy.Curve.AllowZeroRpm);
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

    private static byte ClampDuty(byte duty, byte minimum, byte maximum, bool allowZeroRpm)
    {
        if (allowZeroRpm && duty == 0)
            return 0;

        return Math.Clamp(duty, minimum, maximum);
    }

    /// <summary>
    /// 为启用了多源混合（<see cref="FanCurve.SourceMix"/>）的风扇曲线组装温度字典：把每个
    /// <see cref="TemperatureSourceWeight.SourceId"/>（即 <see cref="TemperatureSourceMode"/> 枚举名，
    /// 如 "CpuCcdAverage"/"GpuCore"）经 <see cref="TemperatureSourceResolver"/> 解析为温度。
    /// 字典键保持与 <see cref="TemperatureSourceWeight.SourceId"/> 完全一致，以便 <see cref="FanCurveCalculator"/>
    /// 按原键查找。无法解析或无效的源被忽略（与计算器忽略缺失源的行为一致）。
    /// </summary>
    private IReadOnlyDictionary<string, float> BuildSourceTemps(
        IReadOnlyList<TemperatureSourceWeight> mix,
        TelemetrySnapshot snapshot,
        string customSensorId)
    {
        var dict = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in mix)
        {
            if (!Enum.TryParse<TemperatureSourceMode>(item.SourceId, ignoreCase: true, out var mode))
                continue;

            var resolution = _temperatureResolver.Resolve(mode, snapshot, customSensorId);
            if (resolution.IsValid)
                dict[item.SourceId] = resolution.Value;
        }

        return dict;
    }

    private static string FanKey(FanTelemetry fan) => $"{fan.ControllerId}:{fan.Index}";
}
