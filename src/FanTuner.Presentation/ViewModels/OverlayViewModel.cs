using CommunityToolkit.Mvvm.ComponentModel;
using FanTuner.Application;
using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL;
using FanTuner.HAL.Abstractions;
using FanTuner.Presentation.Services;
using System.Collections.ObjectModel;
using System.Windows;

namespace FanTuner.Presentation.ViewModels;

public sealed partial class OverlayViewModel : ObservableObject
{
    private readonly ControlEngine _controlEngine;
    private readonly ProfileManager _profileManager;

    public OverlayViewModel(ControlEngine controlEngine, ProfileManager profileManager)
    {
        _controlEngine = controlEngine;
        _profileManager = profileManager;
        _controlEngine.StateUpdated += OnStateUpdated;
    }

    [ObservableProperty]
    private float _cpuTemperature;

    [ObservableProperty]
    private string _cpuTemperatureLabel = "CCD 平均";

    [ObservableProperty]
    private string _ccd1Display = "—";

    [ObservableProperty]
    private string _ccd2Display = "—";

    [ObservableProperty]
    private string _tctlDisplay = "—";

    [ObservableProperty]
    private string _gpuCoreDisplay = "—";

    [ObservableProperty]
    private string _gpuHotspotDisplay = "—";

    [ObservableProperty]
    private string _cpuClockDisplay = "—";

    [ObservableProperty]
    private string _gpuPowerDisplay = "—";

    [ObservableProperty]
    private string _averageFanSpeedDisplay = "—";

    [ObservableProperty]
    private string _pumpSpeedDisplay = "—";

    [ObservableProperty]
    private string _controlSummary = "—";

    [ObservableProperty]
    private string _compactFanSummary = "";

    [ObservableProperty]
    private string _lastUpdateDisplay = "";

    [ObservableProperty]
    private int _fanChannelCount;

    [ObservableProperty]
    private int _activeFanCount;

    public ObservableCollection<OverlayFanItem> Fans { get; } = [];
    public ObservableCollection<float> TemperatureHistory { get; } = [];

    private const int MaxHistory = 90;

    private void OnStateUpdated(object? sender, ControlEngineState state)
    {
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            var reading = CpuTemperatureSelector.SelectDetailed(state.Sensors);
            CpuTemperature = reading.Value;
            CpuTemperatureLabel = reading.SourceLabel;

            Ccd1Display = FormatTemp(FindSensorValue(state.Sensors, s =>
                s.Name.Contains("CCD1", StringComparison.OrdinalIgnoreCase)
                && s.Name.Contains("Tdie", StringComparison.OrdinalIgnoreCase)));

            Ccd2Display = FormatTemp(FindSensorValue(state.Sensors, s =>
                s.Name.Contains("CCD2", StringComparison.OrdinalIgnoreCase)
                && s.Name.Contains("Tdie", StringComparison.OrdinalIgnoreCase)));

            TctlDisplay = FormatTemp(FindSensorValue(state.Sensors, s =>
                s.Name.Contains("Tctl", StringComparison.OrdinalIgnoreCase)
                || s.Name.Contains("Tctl/Tdie", StringComparison.OrdinalIgnoreCase)));

            GpuCoreDisplay = FormatTemp(FindSensorValue(state.Sensors, s =>
                s.Type == SensorType.Temperature
                && (s.Name.Contains("GPU Core", StringComparison.OrdinalIgnoreCase)
                    || s.Name.Equals("GPU", StringComparison.OrdinalIgnoreCase))));

            GpuHotspotDisplay = FormatTemp(FindSensorValue(state.Sensors, s =>
                s.Type == SensorType.Temperature
                && s.Name.Contains("Hot Spot", StringComparison.OrdinalIgnoreCase)));

            var metrics = state.Metrics ?? [];
            var cpuClock = TelemetryMetricQueries.FindFirst(metrics, TelemetryMetricGroup.Cpu, TelemetryMetricType.Clock);
            CpuClockDisplay = cpuClock is null ? "—" : TelemetryMetricQueries.FormatDisplay(cpuClock);

            var gpuPower = TelemetryMetricQueries.FindFirst(metrics, TelemetryMetricGroup.Gpu, TelemetryMetricType.Power);
            GpuPowerDisplay = gpuPower is null ? "—" : TelemetryMetricQueries.FormatDisplay(gpuPower);

            var fanItems = BuildFanItems(state);
            Fans.Clear();
            foreach (var item in fanItems)
                Fans.Add(item);

            FanChannelCount = fanItems.Count;
            ActiveFanCount = fanItems.Count(f => f.IsSpeedValid);

            var validSpeeds = state.Zones
                .SelectMany(z => z.Fans)
                .Where(f => !f.IsPump && FanSpeedValidator.Classify(f.CurrentSpeed, f.CurrentDuty, f.IsGpu) == FanTachQuality.Valid)
                .Select(f => f.CurrentSpeed)
                .ToList();

            AverageFanSpeedDisplay = validSpeeds.Count > 0 ? $"{validSpeeds.Average():F0}" : "—";

            var pump = state.Zones.SelectMany(z => z.Fans).FirstOrDefault(f => f.IsPump);
            PumpSpeedDisplay = pump is null
                ? "—"
                : FanSpeedValidator.Classify(pump.CurrentSpeed, pump.CurrentDuty, pump.IsGpu) == FanTachQuality.Valid
                    ? $"{pump.CurrentSpeed:F0}"
                    : "—";

            var profile = _profileManager.GetActiveProfile();
            var controllableFans = state.Zones.SelectMany(z => z.Fans).Where(f => f.IsControllable && !f.IsGpu).ToList();
            var avgDuty = controllableFans.Count > 0
                ? (int)Math.Round(controllableFans.Average(f => f.CurrentDuty))
                : 0;

            var profileSummary = profile.Mode switch
            {
                ControlMode.Manual => $"手动固定 · PWM {profile.ManualDuty}%",
                ControlMode.Curve => $"智能曲线 · 平均 PWM {avgDuty}%",
                ControlMode.Smart => $"智能模式 · 平均 PWM {avgDuty}%",
                _ => $"平均 PWM {avgDuty}%"
            };

            var coolingSummary = profileSummary;
            var criticalAlert = state.Alerts?.FirstOrDefault(alert => alert.Severity == SafetyAlertSeverity.Critical);
            var warningAlert = state.Alerts?.FirstOrDefault(alert => alert.Severity == SafetyAlertSeverity.Warning);
            if (criticalAlert is not null)
                coolingSummary = criticalAlert.Message;
            else if (warningAlert is not null)
                coolingSummary = warningAlert.Message;
            else if (state.ControlTargets is { Count: > 0 })
            {
                var reason = state.ControlTargets
                    .Select(target => target.Reason)
                    .OrderByDescending(reason => reason is ControlDutyReason.SafetyOverTemperature or ControlDutyReason.SafetySensorLost)
                    .ThenByDescending(reason => reason is ControlDutyReason.LoadPreCooling or ControlDutyReason.CoolingHold)
                    .First();
                coolingSummary = $"{FanChannelViewModel.FormatControlReason(reason)} · 平均 PWM {avgDuty}%";
            }

            ControlSummary = string.IsNullOrWhiteSpace(state.SafetyMessage)
                ? coolingSummary
                : $"{coolingSummary} · {state.SafetyMessage}";

            CompactFanSummary = BuildCompactSummary(reading, fanItems);

            LastUpdateDisplay = state.Timestamp.ToLocalTime().ToString("HH:mm:ss");

            if (reading.Value > 0)
            {
                while (TemperatureHistory.Count >= MaxHistory)
                    TemperatureHistory.RemoveAt(0);
                TemperatureHistory.Add(reading.Value);
            }
        });
    }

    private static List<OverlayFanItem> BuildFanItems(ControlEngineState state)
    {
        var items = new List<OverlayFanItem>();
        foreach (var zone in state.Zones)
        {
            foreach (var fan in zone.Fans)
            {
                var quality = Enum.TryParse<FanTachQuality>(fan.TachQuality, out var q)
                    ? q
                    : FanTachQuality.Unavailable;

                items.Add(new OverlayFanItem
                {
                    Name = string.IsNullOrWhiteSpace(fan.DisplayName) ? fan.Name : fan.DisplayName,
                    SpeedRpm = fan.CurrentSpeed,
                    SpeedDisplay = quality switch
                    {
                        FanTachQuality.Valid => $"{fan.CurrentSpeed:F0}",
                        FanTachQuality.Stopped => "停转",
                        _ => "—"
                    },
                    DutyPercent = fan.CurrentDuty,
                    DutyDisplay = fan.IsGpu ? "—" : $"{fan.CurrentDuty}%",
                    IsPump = fan.IsPump,
                    IsGpu = fan.IsGpu,
                    IsSpeedValid = quality == FanTachQuality.Valid
                });
            }
        }

        return items;
    }

    private static string BuildCompactSummary(CpuTemperatureReading cpu, IReadOnlyList<OverlayFanItem> fans)
    {
        var parts = new List<string>
        {
            $"{cpu.SourceLabel} {cpu.Value:F1}°C"
        };

        foreach (var fan in fans.Where(f => f.IsSpeedValid).Take(5))
            parts.Add($"{ShortName(fan.Name)} {fan.SpeedDisplay}");

        return string.Join("  |  ", parts);
    }

    private static string ShortName(string name)
    {
        if (name.Contains("水泵", StringComparison.Ordinal))
            return "泵";
        if (name.Contains("南桥", StringComparison.Ordinal))
            return "南桥";
        if (name.StartsWith("CPU", StringComparison.Ordinal))
            return name.Replace("风扇", "扇").Trim();
        if (name.Contains("机箱", StringComparison.Ordinal))
            return name.Replace("机箱风扇", "箱").Trim();
        if (name.Contains("显卡", StringComparison.Ordinal))
            return "GPU";
        return name.Length <= 5 ? name : name[..5];
    }

    private static float? FindSensorValue(IReadOnlyList<SensorReading> sensors, Func<SensorReading, bool> predicate)
    {
        var match = sensors
            .Where(s => s.Type == SensorType.Temperature && s is { IsValid: true, Value: > 0 and < 110 })
            .FirstOrDefault(predicate);

        return match?.Value;
    }

    private static string FormatTemp(float? value)
        => value is > 0 and < 110 ? $"{value:F1}°C" : "—";
}

public sealed class OverlayFanItem
{
    public required string Name { get; init; }
    public float SpeedRpm { get; init; }
    public required string SpeedDisplay { get; init; }
    public byte DutyPercent { get; init; }
    public required string DutyDisplay { get; init; }
    public bool IsPump { get; init; }
    public bool IsGpu { get; init; }
    public bool IsSpeedValid { get; init; }
}
