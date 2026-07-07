using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Domain.Tests;

public sealed class FanCurveValidatorTests
{
    [Fact]
    public void Validate_rejects_non_increasing_temperatures()
    {
        var curve = new FanCurve
        {
            MinDuty = 20,
            MaxDuty = 100,
            CurvePoints =
            [
                new CurvePoint(50, 30),
                new CurvePoint(50, 40)
            ]
        };

        var result = FanCurveValidator.Validate(curve);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("递增"));
    }

    [Fact]
    public void Validate_rejects_duty_below_pump_floor()
    {
        var curve = new FanCurve
        {
            MinDuty = 20,
            MaxDuty = 100,
            CurvePoints =
            [
                new CurvePoint(40, 50),
                new CurvePoint(80, 55)
            ]
        };

        var result = FanCurveValidator.Validate(curve, minimumDutyFloor: 60);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_accepts_valid_curve()
    {
        var curve = DefaultFanCurves.CreateBalancedCurve();
        var result = FanCurveValidator.Validate(curve);

        Assert.True(result.IsValid);
    }
}
