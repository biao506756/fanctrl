using FanTuner.Domain.ValueObjects;

namespace FanTuner.Domain.Services;

public static class DefaultFanCurves
{
    /// <summary>
    /// 细颗粒度默认曲线：每 5°C 一档，低速区平缓、高温区加速拉升。
    /// </summary>
    public static FanCurve CreateBalancedCurve() => new()
    {
        MinDuty = 20,
        MaxDuty = 100,
        Hysteresis = 2f,
        StepSize = 1,
        CurvePoints =
        [
            new CurvePoint(35, 20),
            new CurvePoint(40, 24),
            new CurvePoint(45, 28),
            new CurvePoint(50, 33),
            new CurvePoint(55, 40),
            new CurvePoint(60, 48),
            new CurvePoint(65, 56),
            new CurvePoint(70, 66),
            new CurvePoint(75, 78),
            new CurvePoint(80, 90),
            new CurvePoint(85, 100),
        ]
    };

    public static string DescribeCurve(FanCurve curve)
    {
        var points = curve.CurvePoints
            .OrderBy(p => p.TemperatureCelsius)
            .ToList();

        if (points.Count == 0)
            return "未配置曲线点";

        if (points.Count <= 4)
        {
            return string.Join(" · ", points.Select(p => $"{p.TemperatureCelsius:F0}°C→{p.DutyPercent}%"));
        }

        var first = points[0];
        var last = points[^1];
        return $"{first.TemperatureCelsius:F0}°C→{first.DutyPercent}% … {last.TemperatureCelsius:F0}°C→{last.DutyPercent}%（{points.Count} 档）";
    }
}
