using FanTuner.Application.Policies;
using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Tests;

public sealed class SafetyPolicyTests
{
    private readonly SafetyPolicy _policy = new();

    [Fact]
    public void IsCpuTemperatureValid_rejects_zero_and_out_of_range()
    {
        Assert.False(_policy.IsCpuTemperatureValid(new CpuTemperatureSnapshot(0, "—")));
        Assert.False(_policy.IsCpuTemperatureValid(new CpuTemperatureSnapshot(110, "hot")));
        Assert.True(_policy.IsCpuTemperatureValid(new CpuTemperatureSnapshot(62.5f, "CCD 平均")));
    }

    [Fact]
    public void IsOverTemperature_triggers_at_95C()
    {
        var sensors = new List<SensorReading>
        {
            new()
            {
                Identifier = "t1",
                Name = "GPU Core",
                HardwareName = "GPU",
                Type = SensorType.Temperature,
                Value = 94.9f,
                IsValid = true
            }
        };

        Assert.False(_policy.IsOverTemperature(sensors, out _));

        sensors[0].Value = 95f;
        Assert.True(_policy.IsOverTemperature(sensors, out var max));
        Assert.Equal(95f, max);
    }

    [Fact]
    public void SafeFallbackDuty_is_80()
    {
        Assert.Equal(80, _policy.GetSafeFallbackDuty());
    }
}
