using FanTuner.Domain.ValueObjects;

namespace FanTuner.Domain.Services;

public sealed class FanCurveValidationResult
{
    public bool IsValid { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = [];

    public static FanCurveValidationResult Success() => new() { IsValid = true };

    public static FanCurveValidationResult Failure(params string[] errors) => new()
    {
        IsValid = false,
        Errors = errors
    };
}

public static class FanCurveValidator
{
    public static FanCurveValidationResult Validate(FanCurve curve, byte? minimumDutyFloor = null)
    {
        var errors = new List<string>();

        if (curve.MinDuty > curve.MaxDuty)
            errors.Add("最低 PWM 不能高于最高 PWM");

        if (curve.CurvePoints.Count < 2)
            errors.Add("至少需要 2 个曲线点");

        var sorted = curve.CurvePoints.OrderBy(p => p.TemperatureCelsius).ToList();
        for (var i = 0; i < sorted.Count; i++)
        {
            var point = sorted[i];

            if (point.TemperatureCelsius is < 0 or > 120)
                errors.Add($"第 {i + 1} 个点温度超出范围（0–120°C）");

            if (point.DutyPercent > 100)
                errors.Add($"第 {i + 1} 个点 PWM 不能超过 100%");

            if (minimumDutyFloor.HasValue && point.DutyPercent < minimumDutyFloor.Value)
                errors.Add($"第 {i + 1} 个点 PWM 不能低于通道最低 PWM（{minimumDutyFloor.Value}%）");

            if (point.DutyPercent < curve.MinDuty)
                errors.Add($"第 {i + 1} 个点 PWM 不能低于曲线最低 PWM（{curve.MinDuty}%）");

            if (point.DutyPercent > curve.MaxDuty)
                errors.Add($"第 {i + 1} 个点 PWM 不能高于曲线最高 PWM（{curve.MaxDuty}%）");

            if (i > 0 && point.TemperatureCelsius <= sorted[i - 1].TemperatureCelsius)
                errors.Add("曲线点温度必须严格递增");
        }

        return errors.Count == 0
            ? FanCurveValidationResult.Success()
            : FanCurveValidationResult.Failure(errors.ToArray());
    }
}
