using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Policies;

/// <summary>
/// Adds a small, stateful pre-response to a normal temperature curve. The
/// temperature curve remains the source of truth; this policy only moves its
/// target upward when sustained load or a rising temperature warrants it.
/// </summary>
public sealed class AdaptiveCoolingPolicyEngine
{
    private const float LoadEmaWeight = 0.35f;
    private const float HighLoadThreshold = 55f;
    private const float TemperatureHoldThreshold = 58f;
    private readonly Dictionary<string, CoolingState> _states = new(StringComparer.OrdinalIgnoreCase);

    public AdaptiveCoolingDecision Resolve(
        FanChannelPolicy policy,
        FanTelemetry fan,
        TelemetrySnapshot snapshot,
        byte normalDuty,
        int preference,
        bool updateState = true)
    {
        var key = $"{fan.ControllerId}:{fan.Index}";
        var state = _states.TryGetValue(key, out var prior) ? prior : default;
        var now = snapshot.Timestamp;
        var loadMetric = TelemetryMetricQueries.FindCpuTotalLoad(snapshot.Metrics);
        var load = loadMetric?.Value;
        var filteredLoad = load is null
            ? state.FilteredLoad
            : state.HasSample
                ? state.FilteredLoad + (load.Value - state.FilteredLoad) * LoadEmaWeight
                : load.Value;

        var temperature = snapshot.CpuTemperature.Value;
        var hasTemperature = temperature is > 0 and < 110;
        var seconds = state.HasSample
            ? Math.Clamp((float)(now - state.Timestamp).TotalSeconds, 0.1f, 10f)
            : 1f;
        var slope = state.HasSample && hasTemperature
            ? Math.Clamp((temperature - state.Temperature) / seconds, -4f, 4f)
            : 0f;

        var preferenceFactor = 0.35f + Math.Clamp(preference, 0, 100) / 100f * 0.75f;
        var loadBoost = load is null
            ? 0f
            : Math.Clamp((filteredLoad - HighLoadThreshold) / (100f - HighLoadThreshold), 0f, 1f) * 12f;
        var slopeBoost = Math.Clamp(Math.Max(0f, slope) * 2.5f, 0f, 8f);
        var temperatureBoost = hasTemperature
            ? Math.Clamp((temperature - 65f) * 0.15f, 0f, 6f)
            : 0f;

        var requestedBoost = (loadBoost + slopeBoost + temperatureBoost) * preferenceFactor;
        // A short load spike should not make the fan jump. Once the machine is
        // warm, retain a decaying floor for a few ticks after the work ends.
        var isLowLoad = load is not null && filteredLoad < 45f;
        if (isLowLoad && hasTemperature && temperature >= TemperatureHoldThreshold)
            requestedBoost = Math.Max(requestedBoost, Math.Max(0f, state.LastBoost - 1f));
        else if (isLowLoad)
            requestedBoost = Math.Max(0f, state.LastBoost - 1.5f);

        var boost = Math.Clamp((int)Math.Round(requestedBoost), 0, 25);
        var target = (byte)Math.Clamp(normalDuty + boost, policy.MinimumDuty, policy.MaximumDuty);
        // `normalDuty` is the un-smoothed curve target. Apply hysteresis and
        // step limiting once after adding the adaptive demand; feeding an
        // already smoothed value back here would accumulate boost forever.
        target = FanCurveCalculator.ApplySmoothing(
            target,
            fan.LastAppliedDuty,
            policy.Curve.Hysteresis,
            policy.Curve.StepSize);
        target = Math.Clamp(target, policy.MinimumDuty, policy.MaximumDuty);

        if (updateState)
            _states[key] = new CoolingState(filteredLoad, temperature, now, true, boost);

        var reason = boost > 0
            ? (isLowLoad && state.LastBoost > 0 ? ControlDutyReason.CoolingHold : ControlDutyReason.LoadPreCooling)
            : ControlDutyReason.QuietAutomatic;
        return new AdaptiveCoolingDecision(target, reason, load, slope, boost);
    }

    public void Reset() => _states.Clear();

    private readonly record struct CoolingState(
        float FilteredLoad,
        float Temperature,
        DateTimeOffset Timestamp,
        bool HasSample,
        float LastBoost);
}

public readonly record struct AdaptiveCoolingDecision(
    byte TargetDuty,
    ControlDutyReason Reason,
    float? CpuLoad,
    float TemperatureSlope,
    int BoostDuty);
