using FanTuner.Domain.ValueObjects;

namespace FanTuner.Domain.Services;

public static class FanCurveCalculator
{
    /// <summary>Assumed control-loop period used to map <see cref="FanCurve.ResponseTime"/> to an EMA alpha.</summary>
    public static readonly TimeSpan DefaultTickInterval = TimeSpan.FromSeconds(1);

    public static byte CalculateDuty(FanCurve curve, float temperatureCelsius, byte? previousDuty = null)
        => Evaluate(curve, temperatureCelsius, previousDuty is null
            ? null
            : new CurveEvaluation(previousDuty.Value, previousDuty.Value == 0 && curve.AllowZeroRpm, temperatureCelsius)).Duty;

    /// <summary>
    /// 评估曲线占空比，支持多源加权混合温度。
    /// 当 <paramref name="curve"/> 的 <see cref="FanCurve.SourceMix"/> 为空或 null 时退化为单源行为（使用 <paramref name="temperatureCelsius"/>）；
    /// 否则用 <paramref name="sourceTemps"/> 按权重合成温度，再复用既有的迟滞 / 插值 / EMA / 步进逻辑。
    /// </summary>
    /// <param name="curve">风扇曲线。</param>
    /// <param name="temperatureCelsius">单源回退温度；仅在 <see cref="FanCurve.SourceMix"/> 为空或全部源缺失且无前值时使用。</param>
    /// <param name="sourceTemps">多源温度字典，键为 <see cref="TemperatureSourceWeight.SourceId"/>。</param>
    /// <param name="previous">上一拍评估结果，用于迟滞 / EMA / 步进，以及"全部源缺失"时回退到有效温度。</param>
    /// <param name="tickInterval">控制周期，用于 EMA。</param>
    public static CurveEvaluation Evaluate(
        FanCurve curve,
        float temperatureCelsius,
        IReadOnlyDictionary<string, float>? sourceTemps,
        CurveEvaluation? previous = null,
        TimeSpan? tickInterval = null)
    {
        var resolvedTemp = ResolveMixedTemperature(curve, temperatureCelsius, sourceTemps, previous);
        return Evaluate(curve, resolvedTemp, previous, tickInterval);
    }

    public static CurveEvaluation Evaluate(
        FanCurve curve,
        float temperatureCelsius,
        CurveEvaluation? previous = null,
        TimeSpan? tickInterval = null)
    {
        var points = curve.CurvePoints
            .OrderBy(p => p.TemperatureCelsius)
            .ToList();

        if (points.Count == 0)
        {
            var floor = curve.AllowZeroRpm ? (byte)0 : curve.MinDuty;
            return new CurveEvaluation(floor, floor == 0 && curve.AllowZeroRpm, temperatureCelsius);
        }

        // --- Start / stop (zero-RPM) ---
        if (curve.AllowZeroRpm && curve.StopTemperature > 0)
        {
            var startTemp = curve.StartTemperature > 0
                ? curve.StartTemperature
                : curve.StopTemperature + Math.Max(0f, curve.Hysteresis);

            var wasStopped = previous?.IsStopped == true;
            if (wasStopped)
            {
                if (temperatureCelsius < startTemp)
                    return new CurveEvaluation(0, true, temperatureCelsius);
            }
            else if (temperatureCelsius < curve.StopTemperature)
            {
                return new CurveEvaluation(0, true, temperatureCelsius);
            }
        }

        // --- Temperature hysteresis ---
        var effectiveTemp = ApplyTemperatureHysteresis(temperatureCelsius, curve.Hysteresis, previous);

        byte targetDuty = points.Count == 1
            ? points[0].DutyPercent
            : Interpolate(points, effectiveTemp);

        var minDuty = curve.AllowZeroRpm ? (byte)0 : curve.MinDuty;
        targetDuty = Math.Clamp(targetDuty, minDuty, curve.MaxDuty);

        // --- EMA response smoothing ---
        if (previous.HasValue && curve.ResponseTime > TimeSpan.Zero)
        {
            var dt = (tickInterval ?? DefaultTickInterval).TotalSeconds;
            var tau = Math.Max(0.05, curve.ResponseTime.TotalSeconds);
            var alpha = 1.0 - Math.Exp(-dt / tau);
            alpha = Math.Clamp(alpha, 0.05, 1.0);
            var smoothed = previous.Value.Duty + alpha * (targetDuty - previous.Value.Duty);
            targetDuty = (byte)Math.Round(smoothed);
        }

        // --- Step limit ---
        if (previous.HasValue && curve.StepSize > 0)
        {
            var stepDelta = targetDuty - previous.Value.Duty;
            if (stepDelta > curve.StepSize)
                targetDuty = (byte)(previous.Value.Duty + curve.StepSize);
            else if (stepDelta < -curve.StepSize)
                targetDuty = (byte)(previous.Value.Duty - curve.StepSize);
        }

        targetDuty = Math.Clamp(targetDuty, minDuty, curve.MaxDuty);
        var isStopped = curve.AllowZeroRpm && targetDuty == 0;
        return new CurveEvaluation(targetDuty, isStopped, effectiveTemp);
    }

    private static float ApplyTemperatureHysteresis(
        float temperature,
        float hysteresis,
        CurveEvaluation? previous)
    {
        if (!previous.HasValue || hysteresis <= 0)
            return temperature;

        var last = previous.Value.EffectiveTemperature;
        if (temperature >= last)
            return temperature;

        if (temperature <= last - hysteresis)
            return temperature;

        // Within dead-band while cooling — hold last effective temperature.
        return last;
    }

    private static byte Interpolate(IReadOnlyList<CurvePoint> points, float temperature)
    {
        if (temperature <= points[0].TemperatureCelsius)
            return points[0].DutyPercent;

        for (var i = 1; i < points.Count; i++)
        {
            var prev = points[i - 1];
            var next = points[i];

            if (temperature > next.TemperatureCelsius)
                continue;

            var range = next.TemperatureCelsius - prev.TemperatureCelsius;
            if (range <= 0)
                return next.DutyPercent;

            var ratio = (temperature - prev.TemperatureCelsius) / range;
            var duty = prev.DutyPercent + ratio * (next.DutyPercent - prev.DutyPercent);
            return (byte)Math.Round(duty);
        }

        return points[^1].DutyPercent;
    }

    /// <summary>
    /// 按 <see cref="FanCurve.SourceMix"/> 合成温度：各参与源权重先归一化，再加权求合成温度。
    /// 某源在 <paramref name="sourceTemps"/> 中缺失则忽略该源；全部缺失时回退到上一拍有效温度（无前值时回退到 <paramref name="fallbackTemp"/>）。
    /// </summary>
    private static float ResolveMixedTemperature(
        FanCurve curve,
        float fallbackTemp,
        IReadOnlyDictionary<string, float>? sourceTemps,
        CurveEvaluation? previous)
    {
        var mix = curve.SourceMix;
        if (mix is null or { Count: 0 })
            return fallbackTemp;

        double weightSum = 0;
        double weightedSum = 0;
        foreach (var item in mix)
        {
            if (sourceTemps is not null && sourceTemps.TryGetValue(item.SourceId, out var temp))
            {
                weightSum += item.Weight;
                weightedSum += item.Weight * temp;
            }
        }

        // No resolvable source (all missing) → fall back to previous effective temp, else the single-source fallback.
        if (weightSum <= 0)
            return previous.HasValue ? previous.Value.EffectiveTemperature : fallbackTemp;

        return (float)(weightedSum / weightSum);
    }
}
