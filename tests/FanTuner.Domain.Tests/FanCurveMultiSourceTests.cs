using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Domain.Tests;

public class FanCurveMultiSourceTests
{
    [Fact]
    public void Evaluate_SingleSource_Unchanged_Regression()
    {
        // SourceMix 为空时，行为应与既有单源 Evaluate 完全一致（现有测试必须仍通过）。
        var curve = CreateLinearCurve(hysteresis: 0f);

        var single = FanCurveCalculator.Evaluate(curve, 74f);
        var fromOverload = FanCurveCalculator.Evaluate(curve, 74f, new Dictionary<string, float>());

        Assert.Equal(90, single.Duty);
        Assert.Equal(single.Duty, fromOverload.Duty);
        Assert.Equal(single.EffectiveTemperature, fromOverload.EffectiveTemperature);
    }

    [Fact]
    public void Evaluate_TwoSource_WeightedMix_ComputesMixedTemperature()
    {
        // CPU=80°C w=0.7, GPU=60°C w=0.3 → mixed = (0.7*80 + 0.3*60) = 74°C
        var curve = CreateLinearCurve(hysteresis: 0f,
        [
            new TemperatureSourceWeight("CPU", 0.7),
            new TemperatureSourceWeight("GPU", 0.3)
        ]);

        var temps = new Dictionary<string, float> { ["CPU"] = 80f, ["GPU"] = 60f };
        var result = FanCurveCalculator.Evaluate(curve, 0f, temps);

        // 74°C 在 (30→20, 80→100) 上 → 20 + 0.88*80 = 90.4 → 90
        Assert.Equal(74f, result.EffectiveTemperature);
        Assert.Equal(90, result.Duty);
    }

    [Fact]
    public void Evaluate_WeightNormalization_EquivalentForUnnormalizedWeights()
    {
        // w=2 / w=1 应与归一化后的 w=2/3 / w=1/3 等价（先归一化再加权）。
        var temps = new Dictionary<string, float> { ["CPU"] = 80f, ["GPU"] = 60f };

        var curveNormalized = CreateLinearCurve(hysteresis: 0f,
        [
            new TemperatureSourceWeight("CPU", 2.0 / 3.0),
            new TemperatureSourceWeight("GPU", 1.0 / 3.0)
        ]);
        var a = FanCurveCalculator.Evaluate(curveNormalized, 0f, temps);

        var curveRaw = CreateLinearCurve(hysteresis: 0f,
        [
            new TemperatureSourceWeight("CPU", 2),
            new TemperatureSourceWeight("GPU", 1)
        ]);
        var b = FanCurveCalculator.Evaluate(curveRaw, 0f, temps);

        Assert.Equal(a.EffectiveTemperature, b.EffectiveTemperature);
        Assert.Equal(a.Duty, b.Duty);
        // 校验合成温度确实为 73.333...°C: (2*80 + 1*60) / 3
        Assert.Equal(220f / 3f, b.EffectiveTemperature, 3);
    }

    [Fact]
    public void Evaluate_MissingSource_IgnoresAndDoesNotThrow()
    {
        // GPU 缺失 → 仅用 CPU(80°C)；缺失源不应导致崩溃。
        var curve = CreateLinearCurve(hysteresis: 0f,
        [
            new TemperatureSourceWeight("CPU", 0.7),
            new TemperatureSourceWeight("GPU", 0.3)
        ]);

        var temps = new Dictionary<string, float> { ["CPU"] = 80f };
        var result = FanCurveCalculator.Evaluate(curve, 0f, temps);

        // 仅 CPU 参与 → 归一化后权重为 1 → mixed = 80 → 100%
        Assert.Equal(80f, result.EffectiveTemperature);
        Assert.Equal(100, result.Duty);
    }

    [Fact]
    public void Evaluate_AllSourcesMissing_FallsBackToPreviousEffectiveTemperature()
    {
        // 字典为空（全部缺失）且无可用单源 → 回退到上一拍有效温度，不崩。
        var curve = CreateLinearCurve(hysteresis: 0f,
        [
            new TemperatureSourceWeight("CPU", 0.7),
            new TemperatureSourceWeight("GPU", 0.3)
        ]);

        var temps = new Dictionary<string, float>(); // 全部缺失
        var previous = new CurveEvaluation(40, false, 50f);
        var result = FanCurveCalculator.Evaluate(curve, 999f, temps, previous);

        // 回退到 previous.EffectiveTemperature=50 → 20 + (50-30)/50*80 = 52
        Assert.Equal(50f, result.EffectiveTemperature);
        Assert.Equal(52, result.Duty);
    }

    private static FanCurve CreateLinearCurve(
        float hysteresis,
        IReadOnlyList<TemperatureSourceWeight>? sourceMix = null) => new()
    {
        MinDuty = 20,
        MaxDuty = 100,
        Hysteresis = hysteresis,
        StepSize = 0,
        ResponseTime = TimeSpan.Zero,
        SourceMix = sourceMix,
        CurvePoints =
        [
            new CurvePoint(30, 20),
            new CurvePoint(80, 100)
        ]
    };
}
