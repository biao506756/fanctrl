using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Policies;

public sealed class SafetyPolicy
{
    public const float CriticalTemperatureCelsius = 95f;
    public const byte SafeFallbackDuty = 80;
    public const int MaxConsecutiveWriteFailures = 5;

    public bool IsCpuTemperatureValid(CpuTemperatureSnapshot cpu)
        => cpu.Value is > 0 and < 110;

    public bool IsOverTemperature(IReadOnlyList<SensorReading> sensors, out float maxTemperature)
    {
        var temps = sensors
            .Where(s => s is { Type: SensorType.Temperature, IsValid: true })
            .Select(s => s.Value);

        maxTemperature = temps.DefaultIfEmpty(0).Max();
        return maxTemperature >= CriticalTemperatureCelsius;
    }

    public byte GetSafeFallbackDuty() => SafeFallbackDuty;

    public string DescribeSafetyState(SafetyState state) => state switch
    {
        SafetyState.Normal => string.Empty,
        SafetyState.OverTemperature => $"过温保护（{SafeFallbackDuty}%）",
        SafetyState.SensorUnavailable => $"传感器失效，安全转速（{SafeFallbackDuty}%）",
        SafetyState.ActuatorDegraded => "部分风扇写入失败",
        SafetyState.PumpDegraded => "水泵转速异常，请检查 W_PUMP 接口",
        SafetyState.ControlSuspended => "控制已暂停，请检查管理员权限 / PawnIO / BIOS 冲突",
        _ => string.Empty
    };
}
