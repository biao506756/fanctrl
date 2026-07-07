using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL;

namespace FanTuner.Application.History;

public sealed class TelemetryHistoryBuffer
{
    public static readonly TimeSpan DefaultRetention = TimeSpan.FromMinutes(30);

    private readonly Queue<TelemetryHistorySample> _samples = new();
    private readonly object _gate = new();
    private readonly int _maxSamples;

    public TelemetryHistoryBuffer(int? maxSamples = null)
    {
        _maxSamples = maxSamples ?? (int)DefaultRetention.TotalSeconds;
    }

    public event EventHandler? Changed;

    public int Count
    {
        get
        {
            lock (_gate)
                return _samples.Count;
        }
    }

    public void Record(ControlEngineState state)
    {
        var sample = CreateSample(state);
        lock (_gate)
        {
            _samples.Enqueue(sample);
            while (_samples.Count > _maxSamples)
                _samples.Dequeue();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<TelemetryHistorySample> GetSamples(TimeSpan? window = null)
    {
        lock (_gate)
        {
            var items = _samples.ToList();
            if (window is null || items.Count == 0)
                return items;

            var cutoff = items[^1].Timestamp - window.Value;
            return items.Where(s => s.Timestamp >= cutoff).ToList();
        }
    }

    public IReadOnlyList<float> GetSeries(
        Func<TelemetryHistorySample, float?> selector,
        TimeSpan? window = null)
    {
        return GetSamples(window)
            .Select(selector)
            .Where(v => v.HasValue)
            .Select(v => v!.Value)
            .ToList();
    }

    private static TelemetryHistorySample CreateSample(ControlEngineState state)
    {
        var cpuReading = CpuTemperatureSelector.SelectDetailed(state.Sensors);
        var metrics = state.Metrics ?? [];
        var cpuPower = TelemetryMetricQueries.FindFirst(metrics, TelemetryMetricGroup.Cpu, TelemetryMetricType.Power);
        var gpuPower = TelemetryMetricQueries.FindFirst(metrics, TelemetryMetricGroup.Gpu, TelemetryMetricType.Power);
        var gpuTemp = state.Sensors
            .Where(s => s.Type == SensorType.Temperature)
            .FirstOrDefault(s =>
                s.Name.Contains("GPU", StringComparison.OrdinalIgnoreCase)
                || s.HardwareName.Contains("GPU", StringComparison.OrdinalIgnoreCase));

        var controllableFans = state.Zones
            .SelectMany(z => z.Fans)
            .Where(f => f.IsControllable && !f.IsGpu)
            .ToList();

        var fanSamples = controllableFans.Select(f => new FanHistorySample(
            FanChannelIds.Format(f.ControllerId, f.Index),
            string.IsNullOrWhiteSpace(f.DisplayName) ? f.Name : f.DisplayName,
            f.CurrentSpeed,
            f.CurrentDuty,
            f.IsPump)).ToList();

        var validSpeeds = controllableFans
            .Where(f => f.CurrentSpeed > 0)
            .Select(f => f.CurrentSpeed)
            .ToList();

        var avgSpeed = validSpeeds.Count > 0 ? validSpeeds.Average() : 0f;
        var avgDuty = controllableFans.Count > 0
            ? (byte)Math.Round(controllableFans.Average(f => f.CurrentDuty))
            : (byte)0;

        return new TelemetryHistorySample(
            state.Timestamp,
            cpuReading.Value,
            gpuTemp?.Value,
            cpuPower is { IsValid: true } ? cpuPower.Value : null,
            gpuPower is { IsValid: true } ? gpuPower.Value : null,
            avgSpeed,
            avgDuty,
            fanSamples);
    }
}
