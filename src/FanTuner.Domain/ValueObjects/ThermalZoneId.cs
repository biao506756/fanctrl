namespace FanTuner.Domain.ValueObjects;

public readonly record struct ThermalZoneId(Guid Value)
{
    public static ThermalZoneId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
