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
            ResponseTime = TimeSpan.Zero,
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
            ResponseTime = TimeSpan.Zero,
            CurvePoints = [new CurvePoint(50, 10)]
        };

        var duty = FanCurveCalculator.CalculateDuty(curve, 50);
        Assert.Equal(20, duty);
    }

    [Fact]
    public void Evaluate_TemperatureHysteresis_holds_while_cooling_within_band()
    {
        var curve = CreateLinearCurve(hysteresis: 3f);

        var rising = FanCurveCalculator.Evaluate(curve, 60f);
        var held = FanCurveCalculator.Evaluate(curve, 58f, rising); // drop 2°C < hysteresis

        Assert.Equal(rising.Duty, held.Duty);
        Assert.Equal(rising.EffectiveTemperature, held.EffectiveTemperature);
    }

    [Fact]
    public void Evaluate_TemperatureHysteresis_releases_after_enough_drop()
    {
        var curve = CreateLinearCurve(hysteresis: 3f);

        var rising = FanCurveCalculator.Evaluate(curve, 60f);
        var released = FanCurveCalculator.Evaluate(curve, 56f, rising); // drop 4°C > hysteresis

        Assert.True(released.Duty < rising.Duty);
        Assert.Equal(56f, released.EffectiveTemperature);
    }

    [Fact]
    public void Evaluate_ZeroRpm_stops_below_stop_temperature()
    {
        var curve = CreateLinearCurve(hysteresis: 2f);
        curve.AllowZeroRpm = true;
        curve.StopTemperature = 40f;
        curve.StartTemperature = 45f;
        curve.MinDuty = 20;

        var stopped = FanCurveCalculator.Evaluate(curve, 35f);

        Assert.Equal(0, stopped.Duty);
        Assert.True(stopped.IsStopped);
    }

    [Fact]
    public void Evaluate_ZeroRpm_requires_start_temperature_to_resume()
    {
        var curve = CreateLinearCurve(hysteresis: 2f);
        curve.AllowZeroRpm = true;
        curve.StopTemperature = 40f;
        curve.StartTemperature = 45f;

        var stopped = FanCurveCalculator.Evaluate(curve, 35f);
        var stillStopped = FanCurveCalculator.Evaluate(curve, 42f, stopped);
        var resumed = FanCurveCalculator.Evaluate(curve, 46f, stopped);

        Assert.True(stillStopped.IsStopped);
        Assert.Equal(0, stillStopped.Duty);
        Assert.False(resumed.IsStopped);
        Assert.True(resumed.Duty > 0);
    }

    [Fact]
    public void Evaluate_StepSize_limits_pwm_change_per_tick()
    {
        var curve = CreateLinearCurve(hysteresis: 0f);
        curve.StepSize = 5;
        curve.ResponseTime = TimeSpan.Zero;

        var previous = new CurveEvaluation(20, false, 30f);
        var next = FanCurveCalculator.Evaluate(curve, 80f, previous);

        Assert.Equal(25, next.Duty);
    }

    [Fact]
    public void Evaluate_ResponseTime_applies_ema_smoothing()
    {
        var curve = CreateLinearCurve(hysteresis: 0f);
        curve.StepSize = 0;
        curve.ResponseTime = TimeSpan.FromSeconds(3);

        var previous = new CurveEvaluation(20, false, 30f);
        var next = FanCurveCalculator.Evaluate(curve, 80f, previous, TimeSpan.FromSeconds(1));

        // Target at 80°C is 100%; EMA with tau=3s, dt=1s → alpha≈0.283 → ~43
        Assert.InRange(next.Duty, 35, 50);
    }

    private static FanCurve CreateLinearCurve(float hysteresis) => new()
    {
        MinDuty = 20,
        MaxDuty = 100,
        Hysteresis = hysteresis,
        StepSize = 0,
        ResponseTime = TimeSpan.Zero,
        CurvePoints =
        [
            new CurvePoint(30, 20),
            new CurvePoint(80, 100)
        ]
    };
}
