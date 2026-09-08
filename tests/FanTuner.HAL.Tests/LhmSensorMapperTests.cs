using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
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

    [Theory]
    [InlineData(SensorType.Data, 16, 16)]
    [InlineData(SensorType.SmallData, 6144, 6)]
    public void Memory_capacity_is_normalized_to_gib_without_losing_source(SensorType type, float value, float expected)
    {
        var sensor = Reading("/gpu-nvidia/0/smalldata/2", "GPU Memory Total", "ASUS NVIDIA GPU", type, value);
        var metric = Assert.Single(LhmSensorMapper.MapFromSensors([sensor]));

        Assert.Equal(TelemetryMetricType.Data, metric.Type);
        Assert.Equal(TelemetryMetricGroup.Gpu, metric.Group);
        Assert.Equal("GiB", metric.Unit);
        Assert.Equal(expected, metric.Value);
        Assert.Equal(sensor.Identifier, metric.Id);
        Assert.Equal(sensor.Name, metric.SensorName);
        Assert.Equal(sensor.HardwareName, metric.HardwareName);
    }

    [Theory]
    [InlineData("/ram/load/0", "Memory", "Total Memory", SensorType.Load, TelemetryMetricGroup.Memory)]
    [InlineData("/gpu-intel/0/load/0", "GPU Core", "Intel Arc", SensorType.Load, TelemetryMetricGroup.Gpu)]
    [InlineData("/lpc/nct6796/voltage/0", "CPU Core", "Nuvoton NCT6796D-R", SensorType.Voltage, TelemetryMetricGroup.Motherboard)]
    [InlineData("/amdcpu/0/power/1", "CPU SoC", "AMD Ryzen", SensorType.Power, TelemetryMetricGroup.Cpu)]
    public void Stable_hardware_identity_takes_precedence_over_ambiguous_names(string id, string name, string hardware,
        SensorType type, TelemetryMetricGroup expected)
    {
        Assert.Equal(expected, LhmSensorMapper.ResolveGroup(Reading(id, name, hardware, type, 50)));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(-1)]
    public void Capacity_filters_nonfinite_and_negative_values(float value)
    {
        Assert.Empty(LhmSensorMapper.MapFromSensors([Reading("/ram/data/0", "Memory Used", "Total Memory", SensorType.Data, value)]));
    }

    [Fact]
    public void Mapped_physical_memory_is_selected_instead_of_virtual_commit()
    {
        var metrics = LhmSensorMapper.MapFromSensors([
            Reading("/vram/data/2", "Memory Used", "Virtual Memory", SensorType.Data, 80),
            Reading("/vram/load/1", "Memory", "Virtual Memory", SensorType.Load, 90),
            Reading("/ram/data/0", "Memory Used", "Total Memory", SensorType.Data, 32),
            Reading("/ram/data/1", "Memory Available", "Total Memory", SensorType.Data, 96),
            Reading("/ram/load/0", "Memory", "Total Memory", SensorType.Load, 25)
        ]);

        Assert.Equal(32, TelemetryMetricQueries.FindMemoryUsed(metrics)!.Value);
        Assert.Equal(96, TelemetryMetricQueries.FindMemoryAvailable(metrics)!.Value);
        Assert.Equal(25, TelemetryMetricQueries.FindMemoryLoad(metrics)!.Value);
    }

    [Fact]
    public void Gpu_capacity_queries_prefer_dedicated_vram_and_keep_free_total_separate()
    {
        var metrics = LhmSensorMapper.MapFromSensors([
            Reading("/gpu-nvidia/0/smalldata/4", "D3D Shared Memory Used", "NVIDIA", SensorType.SmallData, 10000),
            Reading("/gpu-nvidia/0/smalldata/0", "GPU Memory Free", "NVIDIA", SensorType.SmallData, 4096),
            Reading("/gpu-nvidia/0/smalldata/1", "GPU Memory Used", "NVIDIA", SensorType.SmallData, 2048),
            Reading("/gpu-nvidia/0/smalldata/2", "GPU Memory Total", "NVIDIA", SensorType.SmallData, 6144)
        ]);

        Assert.Equal(2, TelemetryMetricQueries.FindGpuMemoryUsed(metrics)!.Value);
        Assert.Equal(4, TelemetryMetricQueries.FindGpuMemoryAvailable(metrics)!.Value);
        Assert.Equal(6, TelemetryMetricQueries.FindGpuMemoryTotal(metrics)!.Value);
    }

    [Fact]
    public void Gpu_power_in_watts_does_not_use_a_percentage_power_sensor()
    {
        var powerPercentage = Reading("/gpu-nvidia/0/load/4", "GPU Power", "NVIDIA", SensorType.Load, 90);
        var watts = Reading("/gpu-nvidia/0/power/0", "GPU Package", "NVIDIA", SensorType.Power, 110);

        Assert.Null(TelemetryMetricQueries.FindGpuPower(LhmSensorMapper.MapFromSensors([powerPercentage])));
        Assert.Equal(110, TelemetryMetricQueries.FindGpuPower(LhmSensorMapper.MapFromSensors([powerPercentage, watts]))!.Value);
    }

    private static SensorReading Reading(string id, string name, string hardware, SensorType type, float value)
        => new() { Identifier = id, Name = name, HardwareName = hardware, Type = type, Value = value, IsValid = true };
}
