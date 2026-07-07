using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL;

namespace FanTuner.HAL.Tests;

public class CpuTemperatureSelectorTests
{
    [Fact]
    public void SelectDetailed_AveragesCcd1AndCcd2()
    {
        var sensors = new List<SensorReading>
        {
            CreateTemp("amdcpu/0/temperature/2", "CCD1 (Tdie)", 62.5f),
            CreateTemp("amdcpu/0/temperature/3", "CCD2 (Tdie)", 58.5f),
            CreateTemp("amdcpu/0/temperature/0", "Core (Tctl/Tdie)", 78f),
        };

        var reading = CpuTemperatureSelector.SelectDetailed(sensors);

        Assert.Equal(60.5f, reading.Value);
        Assert.Equal(CpuTemperatureSelector.CcdAverageLabel, reading.SourceLabel);
    }

    [Fact]
    public void SelectDetailed_UsesBundledAverageWhenCcdsMissing()
    {
        var sensors = new List<SensorReading>
        {
            CreateTemp("amdcpu/0/temperature/1", "CCDs Average (Tdie)", 61f),
            CreateTemp("amdcpu/0/temperature/0", "Core (Tctl/Tdie)", 90f),
        };

        var reading = CpuTemperatureSelector.SelectDetailed(sensors);

        Assert.Equal(61f, reading.Value);
        Assert.Equal(CpuTemperatureSelector.CcdAverageLabel, reading.SourceLabel);
    }

    private static SensorReading CreateTemp(string id, string name, float value) => new()
    {
        Identifier = id,
        Name = name,
        HardwareName = "AMD Ryzen 9 5900X",
        Type = SensorType.Temperature,
        Value = value,
        IsValid = true
    };
}
