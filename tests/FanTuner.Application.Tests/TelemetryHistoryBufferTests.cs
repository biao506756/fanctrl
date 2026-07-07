using FanTuner.Application;
using FanTuner.Application.History;
using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Tests;

public sealed class TelemetryHistoryBufferTests
{
    [Fact]
    public void Record_trims_to_max_samples()
    {
        var buffer = new TelemetryHistoryBuffer(maxSamples: 3);
        for (var i = 0; i < 5; i++)
            buffer.Record(CreateState(i));

        Assert.Equal(3, buffer.Count);
        var samples = buffer.GetSamples();
        Assert.Equal(2, samples[0].CpuTemperatureCelsius);
    }

    [Fact]
    public void GetSamples_filters_by_window()
    {
        var buffer = new TelemetryHistoryBuffer(maxSamples: 100);
        var now = DateTimeOffset.UtcNow;
        buffer.Record(CreateState(50, now.AddMinutes(-20)));
        buffer.Record(CreateState(60, now.AddMinutes(-2)));
        buffer.Record(CreateState(70, now));

        var recent = buffer.GetSamples(TimeSpan.FromMinutes(5));
        Assert.Equal(2, recent.Count);
        Assert.Equal(60, recent[0].CpuTemperatureCelsius);
    }

    private static ControlEngineState CreateState(float cpuTemp, DateTimeOffset? timestamp = null)
    {
        var sensors = new List<SensorReading>
        {
            new()
            {
                Identifier = "lhm:/amdcpu/0/temperature/0",
                Name = "CCDs Average",
                HardwareName = "AMD Ryzen",
                Type = SensorType.Temperature,
                Value = cpuTemp,
                IsValid = true
            }
        };

        var fan = new Domain.Entities.Fan
        {
            Index = 0,
            Name = "CPU Fan",
            ControllerId = "nct6796d:0",
            CurrentSpeed = 900,
            CurrentDuty = 45,
            IsControllable = true,
            Role = FanRole.Cpu
        };

        var zone = new Domain.Entities.ThermalZone
        {
            Name = "System",
            ZoneType = ZoneType.Cpu,
            Fans = [fan]
        };

        return new ControlEngineState(
            [zone],
            sensors,
            timestamp ?? DateTimeOffset.UtcNow,
            SafetyState.Normal,
            Metrics: []);
    }
}
