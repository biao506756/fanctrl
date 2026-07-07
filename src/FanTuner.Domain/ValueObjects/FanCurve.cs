namespace FanTuner.Domain.ValueObjects;

public sealed class FanCurve
{
    public List<CurvePoint> CurvePoints { get; set; } = [];
    public float Hysteresis { get; set; } = 2f;
    public byte MinDuty { get; set; } = 20;
    public byte MaxDuty { get; set; } = 100;
    public TimeSpan ResponseTime { get; set; } = TimeSpan.FromSeconds(3);
    public byte StepSize { get; set; } = 1;
}
