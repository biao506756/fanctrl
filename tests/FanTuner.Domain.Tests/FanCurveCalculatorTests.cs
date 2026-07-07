using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Domain.Tests;

public class FanCurveCalculatorTests
{
    [Fact]
    public void CalculateDuty_InterpolatesBetweenTwoPoints()
    {
        var curve = new FanCurve
        {
            MinDuty = 20,
            MaxDuty = 100,
            Hysteresis = 0,
            StepSize = 0,
            CurvePoints =
            [
                new CurvePoint(30, 20),
                new CurvePoint(80, 100)
            ]
        };

        var duty = FanCurveCalculator.CalculateDuty(curve, 55);
        Assert.Equal(60, duty);
    }

    [Fact]
    public void CalculateDuty_ClampsToMinDuty()
    {
        var curve = new FanCurve
        {
            MinDuty = 20,
            MaxDuty = 100,
            Hysteresis = 0,
            StepSize = 0,
            CurvePoints = [new CurvePoint(50, 10)]
        };

        var duty = FanCurveCalculator.CalculateDuty(curve, 50);
        Assert.Equal(20, duty);
    }
}
