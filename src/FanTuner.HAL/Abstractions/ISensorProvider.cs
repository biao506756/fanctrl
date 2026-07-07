using FanTuner.Domain.ValueObjects;

namespace FanTuner.HAL.Abstractions;

public interface ISensorProvider
{
    string Id { get; }
    Task<IReadOnlyList<SensorReading>> ReadSensorsAsync(CancellationToken cancellationToken = default);
}
