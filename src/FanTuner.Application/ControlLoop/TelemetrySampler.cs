using FanTuner.Domain.Enums;
using FanTuner.Domain.Entities;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL;
using FanTuner.HAL.Abstractions;
using FanTuner.HAL.Telemetry;

namespace FanTuner.Application.ControlLoop;

public sealed class TelemetrySampler
{
    private readonly IHardwareSession _hardwareSession;

    public TelemetrySampler(IHardwareSession hardwareSession)
    {
        _hardwareSession = hardwareSession;
    }

    public async Task<TelemetrySnapshot> SampleAsync(
        IReadOnlyList<ThermalZone> zones,
        CancellationToken cancellationToken = default)
    {
        _hardwareSession.FanTachService.Refresh();

        var sensors = new List<SensorReading>();
        foreach (var provider in _hardwareSession.SensorProviders)
        {
            var readings = await provider.ReadSensorsAsync(cancellationToken);
            sensors.AddRange(readings);
        }

        var cpuReading = CpuTemperatureSelector.SelectDetailed(sensors);
        var cpuSnapshot = new CpuTemperatureSnapshot(cpuReading.Value, cpuReading.SourceLabel);

        var fanTelemetries = new List<FanTelemetry>();
        foreach (var zone in zones)
        {
            foreach (var fan in zone.Fans)
            {
                if (fan.IsGpu)
                {
                    var gpuReading = _hardwareSession.FanTachService.GpuFans
                        .FirstOrDefault(g => fan.ControllerId == "gpu:" + g.HardwareIdentifier);

                    fanTelemetries.Add(new FanTelemetry(
                        fan.ControllerId,
                        fan.Index,
                        fan.Name,
                        fan.DisplayName,
                        0,
                        gpuReading?.Rpm ?? 0,
                        fan.LastAppliedDuty,
                        FanSpeedValidator.Classify(gpuReading?.Rpm, 0, isGpu: true).ToString(),
                        IsControllable: false,
                        IsGpu: true,
                        fan.IsPump,
                        FanRole.Gpu));
                    continue;
                }

                var controller = _hardwareSession.FanControllers
                    .FirstOrDefault(c => c.Id == fan.ControllerId);

                if (controller is null)
                {
                    fanTelemetries.Add(MapFan(fan, fan.CurrentDuty, fan.CurrentSpeed, fan.TachQuality));
                    continue;
                }

                var duty = await controller.GetDutyAsync(fan.Index, cancellationToken);
                var tach = await controller.GetTachReadingAsync(fan.Index, cancellationToken);

                fanTelemetries.Add(new FanTelemetry(
                    fan.ControllerId,
                    fan.Index,
                    fan.Name,
                    fan.DisplayName,
                    duty,
                    tach.Rpm ?? 0,
                    fan.LastAppliedDuty,
                    tach.Quality.ToString(),
                    fan.IsControllable,
                    fan.IsGpu,
                    fan.IsPump,
                    fan.Role));
            }
        }

        return new TelemetrySnapshot(
            sensors,
            cpuSnapshot,
            fanTelemetries,
            LhmSensorMapper.MapFromSensors(sensors),
            DateTimeOffset.UtcNow);
    }

    private static FanTelemetry MapFan(Fan fan, byte duty, float speed, string quality)
        => new(
            fan.ControllerId,
            fan.Index,
            fan.Name,
            fan.DisplayName,
            duty,
            speed,
            fan.LastAppliedDuty,
            quality,
            fan.IsControllable,
            fan.IsGpu,
            fan.IsPump,
            fan.Role);
}
