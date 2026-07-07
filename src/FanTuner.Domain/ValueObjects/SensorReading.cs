using FanTuner.Domain.Enums;

namespace FanTuner.Domain.ValueObjects;

public sealed class SensorReading
{
    public required string Identifier { get; init; }
    public required string Name { get; init; }
    public required string HardwareName { get; init; }
    public required SensorType Type { get; init; }
    public float Value { get; set; }
    public bool IsValid { get; set; } = true;
}
