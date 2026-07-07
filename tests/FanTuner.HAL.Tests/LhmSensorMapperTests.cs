using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL.Telemetry;

namespace FanTuner.HAL.Tests;

public sealed class LhmSensorMapperTests
{
    [Fact]
    public void MapFromSensors_maps_cpu_clock_with_group_and_unit()
    {
        var sensors = new List<SensorReading>
        {
            new()
            {
                Identifier = "cpu/clock",
                Name = "Core #1",
                HardwareName = "AMD Ryzen 9 5900X",
                Type = SensorType.Clock,
                Value = 4200,
                IsValid = true
            }
        };

        var metrics = LhmSensorMapper.MapFromSensors(sensors);

        Assert.Single(metrics);
        Assert.Equal(TelemetryMetricGroup.Cpu, metrics[0].Group);
        Assert.Equal(TelemetryMetricType.Clock, metrics[0].Type);
        Assert.Equal("MHz", metrics[0].Unit);
    }

    [Fact]
    public void MapFromSensors_filters_invalid_temperature()
    {
        var sensors = new List<SensorReading>
        {
            new()
            {
                Identifier = "gpu/temp",
                Name = "GPU Core",
                HardwareName = "NVIDIA GeForce GTX 1660 SUPER",
                Type = SensorType.Temperature,
                Value = 0,
                IsValid = true
            }
        };

        var metrics = LhmSensorMapper.MapFromSensors(sensors);

        Assert.Empty(metrics);
    }

    [Fact]
    public void MapFromSensors_groups_motherboard_voltage()
    {
        var sensors = new List<SensorReading>
        {
            new()
            {
                Identifier = "mb/vcore",
                Name = "CPU Core",
                HardwareName = "ASRock X570 Steel Legend",
                Type = SensorType.Voltage,
                Value = 1.25f,
                IsValid = true
            }
        };

        var metrics = LhmSensorMapper.MapFromSensors(sensors);

        Assert.Single(metrics);
        Assert.Equal(TelemetryMetricGroup.Motherboard, metrics[0].Group);
        Assert.Equal(TelemetryMetricType.Voltage, metrics[0].Type);
    }

    [Theory]
    [InlineData(SensorType.Power, TelemetryMetricType.Power)]
    [InlineData(SensorType.Load, TelemetryMetricType.Load)]
    [InlineData(SensorType.Control, TelemetryMetricType.FanDuty)]
    public void MapMetricType_maps_sensor_types(SensorType sensorType, TelemetryMetricType expected)
    {
        Assert.Equal(expected, LhmSensorMapper.MapMetricType(sensorType));
    }
}
