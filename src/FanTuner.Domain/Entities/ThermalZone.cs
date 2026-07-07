using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Domain.Entities;

public sealed class ThermalZone
{
    public ThermalZoneId Id { get; init; } = ThermalZoneId.New();
    public string Name { get; set; } = string.Empty;
    public ZoneType ZoneType { get; set; }
    public List<SensorReading> Sensors { get; set; } = [];
    public List<Fan> Fans { get; set; } = [];
    public ControlProfile ActiveProfile { get; set; } = new();
}
