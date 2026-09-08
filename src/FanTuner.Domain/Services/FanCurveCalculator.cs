using FanTuner.Domain.ValueObjects;

namespace FanTuner.Domain.Services;

public static class FanCurveCalculator
{
    public static byte CalculateDuty(FanCurve curve, float temperatureCelsius, byte? previousDuty = null)
    {
        var points = curve.CurvePoints
            .OrderBy(p => p.TemperatureCelsius)
            .ToList();

        if (points.Count == 0)
            return curve.MinDuty;

        byte targetDuty;
        if (points.Count == 1)
        {
            targetDuty = points[0].DutyPercent;
        }
        else
        {
            targetDuty = Interpolate(points, temperatureCelsius);
        }

        targetDuty = Math.Clamp(targetDuty, curve.MinDuty, curve.MaxDuty);

        targetDuty = ApplySmoothing(targetDuty, previousDuty, curve.Hysteresis, curve.StepSize);
        return Math.Clamp(targetDuty, curve.MinDuty, curve.MaxDuty);
    }

    public static byte ApplySmoothing(byte targetDuty, byte? previousDuty, float hysteresis, byte stepSize)
    {
        if (previousDuty.HasValue && hysteresis > 0)
        {
            var delta = targetDuty - previousDuty.Value;
            if (Math.Abs(delta) < hysteresis)
                targetDuty = previousDuty.Value;
        }

        if (previousDuty.HasValue && stepSize > 0)
        {
            var stepDelta = targetDuty - previousDuty.Value;
            if (stepDelta > stepSize)
                targetDuty = (byte)(previousDuty.Value + stepSize);
            else if (stepDelta < -stepSize)
                targetDuty = (byte)(previousDuty.Value - stepSize);
        }

        return targetDuty;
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
}
