using FanTuner.Application.Policies;
using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Tests;

public sealed class TemperatureSourceResolverTests
{
    private readonly TemperatureSourceResolver _resolver = new();

    [Fact]
    public void Resolve_MaxCpuGpu_uses_higher_of_cpu_and_gpu()
    {
        var snapshot = new TelemetrySnapshot(
            [
                new SensorReading
                {
                    Identifier = "gpu/core",
                    Name = "GPU Core",
                    HardwareName = "GPU",
                    Type = SensorType.Temperature,
                    Value = 68f,
                    IsValid = true
                }
            ],
            new CpuTemperatureSnapshot(52f, "CCD 平均"),
            [],
            [],
            DateTimeOffset.UtcNow);

        var result = _resolver.Resolve(TemperatureSourceMode.MaxCpuGpu, snapshot);

        Assert.True(result.IsValid);
        Assert.Equal(68f, result.Value);
    }

    [Fact]
    public void Resolve_MaxCpuGpu_ignores_an_invalid_gpu_temperature()
    {
        var snapshot = new TelemetrySnapshot(
            [
                new SensorReading
                {
                    Identifier = "gpu/core",
                    Name = "GPU Core",
                    HardwareName = "GPU",
                    Type = SensorType.Temperature,
                    Value = 99f,
                    IsValid = false
                }
            ],
            new CpuTemperatureSnapshot(52f, "CCD 平均"),
            [],
            [],
            DateTimeOffset.UtcNow);

        var result = _resolver.Resolve(TemperatureSourceMode.MaxCpuGpu, snapshot);

        Assert.True(result.IsValid);
        Assert.Equal(52f, result.Value);
    }

    [Fact]
    public void Resolve_Fixed_returns_valid_constant()
    {
        var snapshot = new TelemetrySnapshot(
            [],
            new CpuTemperatureSnapshot(0, "—"),
            [],
            [],
            DateTimeOffset.UtcNow);

        var result = _resolver.Resolve(TemperatureSourceMode.Fixed, snapshot);

        Assert.True(result.IsValid);
        Assert.Equal(50f, result.Value);
    }
}
