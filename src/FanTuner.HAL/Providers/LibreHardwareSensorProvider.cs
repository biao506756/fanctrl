using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL.Abstractions;
using LibreHardwareMonitor.Hardware;
using DomainSensorType = FanTuner.Domain.Enums.SensorType;
using LhmSensorType = LibreHardwareMonitor.Hardware.SensorType;

namespace FanTuner.HAL.Providers;

public sealed class LibreHardwareSensorProvider : ISensorProvider
{
    private readonly Computer _computer;

    public LibreHardwareSensorProvider(Computer computer)
    {
        _computer = computer;
        Id = "lhm:default";
    }

    public string Id { get; }

    public Task<IReadOnlyList<SensorReading>> ReadSensorsAsync(CancellationToken cancellationToken = default)
    {
        var readings = new List<SensorReading>();

        foreach (var hardware in _computer.Hardware)
            CollectSensors(hardware, readings);

        return Task.FromResult<IReadOnlyList<SensorReading>>(readings);
    }

    private void CollectSensors(IHardware hardware, List<SensorReading> readings)
    {
        hardware.Update();

        foreach (var subHardware in hardware.SubHardware)
            CollectSensors(subHardware, readings);

        foreach (var sensor in hardware.Sensors)
        {
            if (sensor.Value is not { } value)
                continue;

            if (!TryMapSensorType(sensor.SensorType, out var type))
                continue;

            readings.Add(new SensorReading
            {
                Identifier = $"{hardware.Identifier}/{sensor.Identifier}",
                Name = sensor.Name,
                HardwareName = hardware.Name,
                Type = type,
                Value = value,
                IsValid = float.IsFinite(value)
            });
        }
    }

    private static bool TryMapSensorType(LhmSensorType sensorType, out DomainSensorType type)
    {
        switch (sensorType)
        {
            case LhmSensorType.Temperature:
                type = DomainSensorType.Temperature;
                return true;
            case LhmSensorType.Voltage:
                type = DomainSensorType.Voltage;
                return true;
            case LhmSensorType.Fan:
                type = DomainSensorType.Fan;
                return true;
            case LhmSensorType.Load:
                type = DomainSensorType.Load;
                return true;
            case LhmSensorType.Clock:
            case LhmSensorType.Frequency:
                type = DomainSensorType.Clock;
                return true;
            case LhmSensorType.Power:
                type = DomainSensorType.Power;
                return true;
            case LhmSensorType.Current:
                type = DomainSensorType.Current;
                return true;
            case LhmSensorType.Control:
                type = DomainSensorType.Control;
                return true;
            case LhmSensorType.Data:
                type = DomainSensorType.Data;
                return true;
            case LhmSensorType.SmallData:
                type = DomainSensorType.SmallData;
                return true;
            default:
                type = default;
                return false;
        }
    }
}
