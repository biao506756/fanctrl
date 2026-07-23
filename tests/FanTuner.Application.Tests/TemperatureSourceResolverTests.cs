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

    [Fact]
    public void Resolve_MinAll_uses_lowest_valid_sensor()
    {
        var snapshot = CreateMultiSensorSnapshot();

        var result = _resolver.Resolve(TemperatureSourceMode.MinAll, snapshot);

        Assert.True(result.IsValid);
        Assert.Equal(40f, result.Value);
        Assert.Equal("最低温", result.SourceLabel);
    }

    [Fact]
    public void Resolve_AverageAll_averages_valid_sensors()
    {
        var snapshot = CreateMultiSensorSnapshot();

        var result = _resolver.Resolve(TemperatureSourceMode.AverageAll, snapshot);

        Assert.True(result.IsValid);
        Assert.Equal(55f, result.Value);
    }

    [Fact]
    public void Resolve_MaxAll_uses_highest_valid_sensor()
    {
        var snapshot = CreateMultiSensorSnapshot();

        var result = _resolver.Resolve(TemperatureSourceMode.MaxAll, snapshot);

        Assert.True(result.IsValid);
        Assert.Equal(70f, result.Value);
    }

    [Fact]
    public void Resolve_CustomSensor_matches_identifier()
    {
        var snapshot = CreateMultiSensorSnapshot();

        var result = _resolver.Resolve(TemperatureSourceMode.CustomSensor, snapshot, "mb/vrm");

        Assert.True(result.IsValid);
        Assert.Equal(70f, result.Value);
        Assert.Equal("VRM", result.SourceLabel);
    }

    [Fact]
    public void Resolve_CustomSensor_falls_back_when_missing()
    {
        var snapshot = CreateMultiSensorSnapshot();

        var result = _resolver.Resolve(TemperatureSourceMode.CustomSensor, snapshot, "missing");

        Assert.True(result.IsValid);
        Assert.Equal(52f, result.Value);
    }

    private static TelemetrySnapshot CreateMultiSensorSnapshot()
        => new(
            [
                new SensorReading
                {
                    Identifier = "cpu/ccd",
                    Name = "CCD1",
                    HardwareName = "CPU",
                    Type = SensorType.Temperature,
                    Value = 40f,
                    IsValid = true
                },
                new SensorReading
                {
                    Identifier = "gpu/core",
                    Name = "GPU Core",
                    HardwareName = "GPU",
                    Type = SensorType.Temperature,
                    Value = 55f,
                    IsValid = true
                },
                new SensorReading
                {
                    Identifier = "mb/vrm",
                    Name = "VRM",
                    HardwareName = "Motherboard",
                    Type = SensorType.Temperature,
                    Value = 70f,
                    IsValid = true
                }
            ],
            new CpuTemperatureSnapshot(52f, "CCD 平均"),
            [],
            [],
            DateTimeOffset.UtcNow);
}
