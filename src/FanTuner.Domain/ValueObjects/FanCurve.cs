namespace FanTuner.Domain.ValueObjects;

public sealed class FanCurve
{
    public List<CurvePoint> CurvePoints { get; set; } = [];

    /// <summary>Temperature hysteresis in °C. Reduces duty chatter when temperature oscillates.</summary>
    public float Hysteresis { get; set; } = 2f;

    public byte MinDuty { get; set; } = 20;
    public byte MaxDuty { get; set; } = 100;

    /// <summary>EMA time constant for duty smoothing. Zero disables EMA (step limit still applies).</summary>
    public TimeSpan ResponseTime { get; set; } = TimeSpan.Zero;

    /// <summary>Max PWM change per control tick after smoothing.</summary>
    public byte StepSize { get; set; } = 1;

    /// <summary>When true, duty may drop to 0% below <see cref="StopTemperature"/>.</summary>
    public bool AllowZeroRpm { get; set; }

    /// <summary>Stop fans (0%) when temperature falls below this (°C). Used only if <see cref="AllowZeroRpm"/>.</summary>
    public float StopTemperature { get; set; }

    /// <summary>
    /// Restart from zero-RPM when temperature rises to this (°C).
    /// If unset (0) while stop is configured, defaults to StopTemperature + Hysteresis.
    /// </summary>
    public float StartTemperature { get; set; }

    /// <summary>
    /// 多源混合温度配置。为空或 null 时退化为单源行为（使用 <see cref="FanCurveCalculator.Evaluate(FanCurve, float, FanTuner.Domain.ValueObjects.CurveEvaluation?, System.TimeSpan?)"/> 传入的 <c>temperatureCelsius</c>）。
    /// 每项 <see cref="TemperatureSourceWeight.SourceId"/> 须匹配多源温度字典的键，权重会先归一化再加权合成温度。
    /// </summary>
    public IReadOnlyList<TemperatureSourceWeight>? SourceMix { get; init; }
}
