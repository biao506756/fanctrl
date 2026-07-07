namespace FanTuner.Domain.ValueObjects;

public readonly record struct CpuTemperatureSnapshot(float Value, string SourceLabel);
