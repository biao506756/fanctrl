namespace FanTuner.Domain.ValueObjects;

public readonly record struct CurvePoint(float TemperatureCelsius, byte DutyPercent)
{
    public void Deconstruct(out float temperatureCelsius, out byte dutyPercent)
    {
        temperatureCelsius = TemperatureCelsius;
        dutyPercent = DutyPercent;
    }
}
